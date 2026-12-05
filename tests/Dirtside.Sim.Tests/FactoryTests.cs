using Dirtside.Sim;
using Dirtside.Sim.Factory;

namespace Dirtside.Sim.Tests;

public class FactoryTests
{
    private static readonly Catalog Cat = new();
    private sealed class Bench
    {
        public readonly World World = new(1, 96); public readonly Map Map = new(128); public readonly Works W; public Bench() => W = new Works(World, Cat, Map) { FreePower = true };
        public int Put(string kind, int x, int z, int dir, int param = -1) { var id = W.Plan(Cat.Building(kind), x, z, dir, param, 0, "test"); W.Finish(id); return id; }
        public void Run(int ticks) { for (var i = 0; i < ticks; i++) { World.Begin(); W.Step(); } }
        public int Slot(int x, int z) => W.Things[Map.Top[Map.At(x, z)] - 1].Slot;
        public string? Books() { Array.Clear(W.Ledger.Held); W.Tally(W.Ledger.Held); var i = W.Ledger.Check(); return i < 0 ? null : Cat.Items[i]; }
    }

    /// <summary>A lane carries four items a second for ever, over corners, bridges and the seams between runs.</summary>
    [Fact]
    public void ABeltKeepsItsPace()
    {
        var b = new Bench(); int ore = Cat.Item("Iron ore"), heap = b.Put("heap", 60, 20, 0); for (var x = 10; x < 50; x++) b.Put("belt", x, 20, 0); var up = b.Put("belt_bridge_up", 50, 20, 0); var down = b.Put("belt_bridge_down", 59, 20, 0); b.W.Pair(up, down); b.Run(1);
        for (var t = 0; t < 4000; t++) { b.W.Load(b.Slot(10, 20), 0, ore); b.Run(1); }
        var got = b.W.Stores[b.W.Things[heap].Slot].Has[ore]; Assert.InRange(got, (4000 - 1100) / 5 - 30, 4000 / 5); Assert.Null(b.Books());
    }

    /// <summary>Belts changed while loaded, splitters put into them, lanes kept apart: nothing is made or lost, and each half gets its share.</summary>
    [Fact]
    public void ASplitterSharesAndLosesNothing()
    {
        var b = new Bench(); int ore = Cat.Item("Iron ore"), coal = Cat.Item("Coal"); b.Put("lander", 100, 100, 0); for (var x = 10; x < 40; x++) b.Put("belt", x, 20, 0); int h1 = b.Put("heap", 40, 20, 0), h2 = b.Put("heap", 40, 22, 0); b.Run(1);
        for (var t = 0; t < 300; t++) { b.W.Load(b.Slot(10, 20), 0, ore); b.W.Load(b.Slot(10, 20), 1, coal); b.Run(1); }
        var split = b.Put("belt_splitter", 20, 20, 0, 0); b.Put("belt", 21, 21, 1); b.Put("belt", 21, 22, 0); for (var x = 22; x < 40; x++) b.Put("belt", x, 22, 0); b.Run(1); Assert.Null(b.Books());
        for (var t = 0; t < 4000; t++) { b.W.Load(b.Slot(10, 20), 0, ore); b.W.Load(b.Slot(10, 20), 1, coal); b.Run(1); }
        Store a = b.W.Stores[b.W.Things[h1].Slot], c = b.W.Stores[b.W.Things[h2].Slot]; Assert.Null(b.Books()); Assert.InRange(c.Has[ore], 300, 420); Assert.InRange(a.Has[ore] - c.Has[ore], -20, 90); Assert.InRange(a.Has[coal] - c.Has[coal], -20, 90);
    }

    /// <summary>The great splitter of crude stops when one of its four products can't leave, as its makers say it should.</summary>
    [Fact]
    public void AStillChokesOnOneFullPipe()
    {
        var b = new Bench(); var crude = Cat.Recipes.First(r => r.In.Length == 1 && r.In[0].Item == Cat.Item("Crude") && r.Machine == "Still"); b.W.Allowed[crude.Index] = true; var id = b.Put("still", 30, 30, 0, crude.Index); b.Run(1);
        ref var m = ref b.W.Machines[b.W.Things[id].Slot]; for (var k = 0; k < 40; k++) { m.In[0] += 600; b.W.Ledger.Brought[Cat.Item("Crude")] += 600; b.Run(700); }
        Assert.Equal(Doing.Full, b.W.Machines[0].State); Assert.Null(b.Books());
        b.Put("pipe", 33, 30, 0); b.Run(1200); Assert.Equal(Doing.Full, b.W.Machines[0].State);   // only one of the four has a way out
    }

    /// <summary>One day of both sides: same seed, same world; another seed, another; the books of both sides add up; bodies taken by the battle come back or are mourned.</summary>
    [Fact]
    public void ADayIsTheSameTwiceAndAddsUp()
    {
        static (long, FactorySim) Day(ulong seed)
        {
            var sim = new FactorySim(seed); long h = 17; for (var t = 1; t <= 30000; t++) { sim.Step(); if (t % 5000 == 0) Assert.Null(sim.Rules.Audit()); }
            foreach (ref readonly var b in sim.Bodies) h = h * 31 + BitConverter.DoubleToInt64Bits(b.X) + BitConverter.DoubleToInt64Bits(b.Z) + b.Load.Item; return (h, sim);
        }
        var (a, sim) = Day(5); Assert.Equal(a, Day(5).Item1); Assert.NotEqual(a, Day(6).Item1);
        var fighter = -1; foreach (ref readonly var b in sim.Bodies) if (sim.Kinds[b.Kind].Name == "bug_hurrier") fighter = b.Id; sim.World.Claim(fighter); var x = sim.World.Bodies.Of(fighter).X; for (var t = 0; t < 400; t++) sim.Step(); Assert.Equal(x, sim.World.Bodies.Of(fighter).X);
        sim.World.Release(fighter); var dead = 0; foreach (ref readonly var b in sim.Bodies) if (b.Side == Side.Bugs && b.Act != Act.Dead && dead++ < 12) sim.World.Kill(b.Id); var man = sim.Rules.People!.All[3]; sim.World.Kill(man.Body);
        for (var t = 0; t < 24000; t++) sim.Step(); Assert.Null(sim.Rules.Audit()); Assert.True(man.Dead); var left = 0; foreach (ref readonly var b in sim.Bodies) if (b.Side == Side.Bugs && b.Act == Act.Dead) left++; Assert.True(left <= 2, $"{left} of the fallen still lie there");
    }

    /// <summary>The hurt are mended where they are, by somebody who walks there; the dead are carried to their grave by somebody.</summary>
    [Fact]
    public void AMedicWalksToTheHurtAndTheDeadAreCarried()
    {
        var sim = new FactorySim(7, null, bugs: false); var p = sim.Rules.People!; for (var t = 0; t < 4000; t++) sim.Step(); var hurt = p.All[5]; hurt.Hurt = true; p.SetJob(p.All[9], Job.Medic); sim.World.Kill(p.All[12].Body); var lay = sim.World.Bodies.Of(p.All[12].Body); var mendedAt = 99.0; var carried = 0.0;
        for (var t = 0; t < 60000 && (hurt.Hurt || !p.All[12].Buried); t++)
        {
            var was = hurt.Hurt; if (was && p.All[9].Job != Job.Medic && p.All[9].Helps < 0) p.SetJob(p.All[9], Job.Medic); sim.Step(); if (was && !hurt.Hurt) { var a = sim.World.Bodies.Of(hurt.Body); var b = sim.World.Bodies.Of(p.All[9].Body); mendedAt = Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z); }
            if (!p.All[12].Buried) { var c = sim.World.Bodies.Of(p.All[12].Body); carried = Math.Max(carried, Math.Abs(c.X - lay.X) + Math.Abs(c.Z - lay.Z)); }
        }
        Assert.InRange(mendedAt, 0, 5); Assert.True(p.All[12].Buried, "nobody buried him"); Assert.True(carried > 10, $"he was carried {carried:F1} m"); Assert.Null(sim.Rules.Audit());
    }

    /// <summary>The target of COLONIES.md 10.3 is in the tool (factory speed). Here only: a settled factory gives the collector nothing to do.</summary>
    [Fact]
    public void BeltsArmsAndMachinesAllocateNothing()
    {
        var b = new Bench(); int ore = Cat.Item("Iron ore"), coal = Cat.Item("Coal"); for (var x = 10; x < 60; x++) { b.Put("belt", x, 20, 0); b.Put("belt", x, 26, 0); } for (var x = 12; x < 50; x += 3) { b.Put("furnace", x, 22, 0, Cat.Recipe("Iron~").Index); b.Put("arm", x + 1, 21, 1); b.Put("arm", x + 1, 25, 1); } b.Put("heap", 60, 26, 0); b.Run(10);
        for (var t = 0; t < 2000; t++) { b.W.Load(b.Slot(10, 20), 0, ore); b.W.Load(b.Slot(10, 20), 1, coal); b.Run(1); }
        var before = GC.GetAllocatedBytesForCurrentThread(); b.Run(2000); Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before); Assert.True(b.W.Ledger.Made[Cat.Item("Iron")] > 20); Assert.Null(b.Books());
    }
}
