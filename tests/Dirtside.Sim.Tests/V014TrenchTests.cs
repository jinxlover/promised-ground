using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.4 note 8 (men float in trenches), crash and rule checks only: one trench depth from war.json digIn.depth reaches the war's ground and field; a man standing
/// on the floor of a dug trench has his eyes over the lip and over the heap beside it (the rules see out), crouched he is under the lip; no man in a trench is lifted.</summary>
public class V014TrenchTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 1, Bugs: 0, Stock: 4, Works: false);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));

    private sealed class Flat : ILand
    {
        public ulong Seed => 1; public double HalfSize => 4000;
        public float Height(double x, double z) => 0;
        public float Sample(double x, double z, out LandKind kind) { kind = default; return 0; }
        public void Trees(int cellX, int cellZ, List<LandTree> into) { }
    }

    /// <summary>The number is in the data, the settings page can change it, and a war hands it to its ground and its field (cover, shots, feet and the drawn cut read those).</summary>
    [Fact]
    public void TheDepthIsOneNumberFromTheData()
    {
        var d = BattleData.Load(); Assert.Equal(1.45f, d.DigIn.Depth); Assert.True(d.DigIn.Heap is > 0 and < 0.3f);
        using var s = BattleSim.NewWar(9, Small, With(("war.digIn.depth", 1.6f), ("war.digIn.heap", 0.1f), ("war.start.workers", 0), ("war.builders.kit", 0)));
        var field = (BattleField)typeof(BattleSim).GetField("_field", Any)!.GetValue(s)!;
        Assert.Equal(1.6f, s.Earth.TrenchDepth); Assert.Equal(1.6f, field.TrenchDepth); Assert.Equal(0.1f, s.Earth.TrenchHeap);
        s.Earth.Dig(100, 100, 110, 100); Assert.Equal(s.Earth.Base(105, 100) - 1.6f, s.Earth.Height(105, 100), 0.03f);
        // No lift: a man the rules have in a trench, up to fire, is drawn with his feet on the drawn ground (BodyView.Lift 0).
        var b = (Body[])typeof(BattleSim).GetField("_b", Any)!.GetValue(s)!; var i = Array.FindIndex(b, x => x.Side == Side.Humans && x.Act != Act.Dead && !x.Gone && !x.Riding && x.Within < 0);
        Assert.True(i >= 0, "no man to look at"); b[i].InTrench = true; b[i].Up = true; b[i].Where = 1; typeof(BattleSim).GetMethod("Show", Any)!.Invoke(s, null);
        var seen = false; foreach (var v in s.Bodies) if (v.Id == b[i].Id) { seen = true; Assert.Equal(0f, v.Lift); }
        Assert.True(seen, "the man is not in the view");
    }

    /// <summary>The owner: standing on the floor just his head pokes up and that is how he fires; crouching hides him. The rules' own sight line (Footing.Clear) from his
    /// eyes goes over the lip and the heap to bugs 30 m out on either side, all along the trench.</summary>
    [Fact]
    public void A_man_standing_on_the_floor_sees_over_the_lip_and_the_heap()
    {
        var d = BattleData.Load(); var depth = d.DigIn.Depth; var e = new Earth(new Flat()) { TrenchDepth = depth, TrenchHeap = d.DigIn.Heap }; e.Dig(-40, 0, 40, 0);
        var field = new BattleField { HalfSize = 60, Surface = (x, z) => e.Roofed(x, z), Land = e, TrenchHalf = Earth.FloorHalf, TrenchDepth = depth };
        var g = new Footing(field);
        for (var x = -30f; x <= 30; x += 1.5f)
        {
            var floor = e.Height(x, 0); Assert.Equal(e.Base(x, 0) - depth, floor, 0.03f);
            var lip = e.Roofed(x, Earth.TopHalf); Assert.True(floor + d.Steer.Eye > lip + 0.1f, $"at {x}: eyes {floor + d.Steer.Eye:0.00}, lip {lip:0.00}");
            Assert.True(floor + d.Steer.CrouchEye < lip, $"at {x}: crouched eyes {floor + d.Steer.CrouchEye:0.00} over the lip {lip:0.00}");
            var eye = g.Walk(x, 0) + d.Steer.Eye - depth; // as the rules put it (BattleSim.Men TrenchEye)
            foreach (var side in new[] { -1f, 1f }) Assert.True(g.Clear(x, eye, 0, x, 0.45f, side * 30), $"at {x}: a man in the trench can't see out on side {side} (eye {eye:0.00})");
        }
    }
}
