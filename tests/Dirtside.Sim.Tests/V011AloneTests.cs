using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.1, track select (A3.1): a man told alone (Order.Man) keeps his order through a save and a load, and the next order to his whole squad brings him back. Crash and
/// break checks only; seen failing once with its part broken on purpose (docs/reports/v011-select.md).</summary>
public class V011AloneTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static bool Alone(BattleSim s, int body)
    {
        var a = (Array)typeof(BattleSim).GetField("_alone", Any)!.GetValue(s)!; var slot = body & 0xFFFF; if (slot >= a.Length) return false; var one = a.GetValue(slot)!;
        return (byte)one.GetType().GetField("Go")!.GetValue(one)! != 0 && (int)one.GetType().GetField("Id")!.GetValue(one)! == body;
    }

    [Fact]
    public void A_man_told_alone_is_saved_and_his_squad_brings_him_back()
    {
        using var s = BattleSim.NewWar(7, new WarSetup(Half: 1500, Apart: 2400, Squads: 2, Bugs: 0), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0 }));
        for (var i = 0; i < 20; i++) s.Step(); var g = new GroupInfo[512]; var n = s.CopyGroups(g); var q = g[..n].First(x => x.Kind == GroupKind.Squad && x.Side == Side.Humans && x.Able > 0);
        var man = s.Bodies.ToArray().First(b => b.Act != Act.Dead && s.GroupOf(b.Id) == q.Number).Id; s.Give(new Order(OrderKind.Move, q.Number, q.X + 25, q.Z, Man: man)); for (var i = 0; i < 40; i++) s.Step();
        Assert.True(Alone(s, man), "the man was not told alone"); Assert.Equal(q.Number, s.GroupOf(man));
        var folder = Path.Combine(Path.GetTempPath(), "dirtside-v011-alone-" + Environment.ProcessId); Directory.CreateDirectory(folder); var file = Path.Combine(folder, "alone.war");
        try
        {
            WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 6), 1, "", "test")).Write(file); using var l = WarSave.Load(file);
            Assert.True(Alone(l, man), "the man told alone was not alone after a load"); for (var i = 0; i < 60; i++) l.Step();
            l.Give(new Order(OrderKind.Move, q.Number, q.X - 20, q.Z)); Assert.False(Alone(l, man), "an order to his whole squad didn't bring him back"); for (var i = 0; i < 40; i++) l.Step();
        }
        finally { Directory.Delete(folder, true); }
    }
    [Fact]
    public void A_man_patrolling_alone_turns_at_the_end()
    {
        using var s = BattleSim.NewWar(7, new WarSetup(Half: 1500, Apart: 2400, Squads: 2, Bugs: 0), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0 }));
        for (var i = 0; i < 20; i++) s.Step(); var g = new GroupInfo[512]; var n = s.CopyGroups(g); var q = g[..n].First(x => x.Kind == GroupKind.Squad && x.Side == Side.Humans && x.Able > 0);
        var body = s.Bodies.ToArray().First(b => b.Act != Act.Dead && s.GroupOf(b.Id) == q.Number); s.Give(new Order(OrderKind.Patrol, q.Number, (float)body.X + 6, (float)body.Z, Man: body.Id)); for (var i = 0; i < 600; i++) s.Step();
        var a = (Array)typeof(BattleSim).GetField("_alone", Any)!.GetValue(s)!; var one = a.GetValue(body.Id & 0xFFFF)!;
        Assert.True(Alone(s, body.Id), "the man was not told alone"); Assert.Equal((byte)2, (byte)one.GetType().GetField("Go")!.GetValue(one)!); // still on his patrol, not holding at its end
    }
}
