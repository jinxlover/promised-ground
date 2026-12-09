using System.Numerics;
using System.Reflection;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>Build 5, track fog (item 13): a sign stands on its unit at every zoom and speed. Does-it-break checks only; seen failing once with the join rule broken on purpose
/// (docs/reports/b5-fog.md).</summary>
public class B5SignTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static object? Call(object? o, string name, params object?[] args) => typeof(WarMarks).GetMethod(name, Any)!.Invoke(o, args);
    /// <summary>Review: a squad's sign is the mean of its men as drawn, frame after frame (it once summed last frame's mean in again and drifted away from its men).</summary>
    [Fact]
    public void ASquadSignStaysOnItsMenFrameAfterFrame()
    {
        using var war = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0)); war.Step();
        var marks = (WarMarks)Activator.CreateInstance(typeof(WarMarks), true)!; var sums = new Dictionary<int, (float X, float Z, int N)>();
        foreach (var b in war.Bodies.ToArray()) { if (b.Side != Side.Humans || b.Act == Act.Dead) continue; var g = war.GroupOf(b.Id); if (g < 0) continue; sums.TryGetValue(g, out var s); sums[g] = (s.X + (float)b.X, s.Z + (float)b.Z, s.N + 1); }
        Assert.NotEmpty(sums);
        for (var frame = 0; frame < 3; frame++)
        {
            Call(marks, "MenOf", war, 1f);
            foreach (var (g, s) in sums) { var at = (Vector2)Call(marks, "GroupAt", g)!; var mean = new Vector2(s.X / s.N, s.Z / s.N); Assert.True(Vector2.Distance(at, mean) < 0.05f, $"frame {frame}: group {g}'s sign at {at}, its men at {mean}"); }
        }
    }
}
