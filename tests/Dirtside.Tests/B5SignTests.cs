using System.Numerics;
using System.Reflection;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Tests;

/// <summary>Build 5, track fog (item 13): a sign stands on its unit at every zoom and speed. Does-it-break checks only; seen failing once with the join rule broken on purpose
/// (docs/reports/b5-fog.md).</summary>
public class B5SignTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static object? Call(object? o, string name, params object?[] args) => typeof(WarMarks).GetMethod(name, Any)!.Invoke(o, args);

    /// <summary>A truck at 20 m/s: its sign is where the crowd draws it in every frame between ticks; with the riders' squad on it moving and two squads standing close behind, at the
    /// widest zoom, the moving sign is never joined with them and stays on the truck; the two standing ones join on one of them, not between.</summary>
    [Fact]
    public void ASignStaysOnAFastTruck()
    {
        var marks = (WarMarks)Activator.CreateInstance(typeof(WarMarks), true)!; const float speed = 20;
        for (var tick = 1; tick <= 40; tick++)
        {
            float now = tick * speed / ISimView.TicksPerSecond, before = (tick - 1) * speed / ISimView.TicksPerSecond; var truck = new BodyView { Id = 7, X = now, Z = 3, Velocity = new Vector2(speed, 0), Carrier = -1 };
            for (var f = 0; f <= 4; f++)
            {
                var blend = f / 4f; var drawn = before + (now - before) * blend; var sign = (Vector2)Call(null, "Drawn", truck, blend)!;
                Assert.True(MathF.Abs(sign.X - drawn) < 0.01f && MathF.Abs(sign.Y - 3) < 0.01f, $"tick {tick}, blend {blend}: the sign is at {sign.X:F2}, the truck at {drawn:F2}");
                Call(marks, "Clear"); Call(marks, "Put", true, sign.X, sign.Y, 1, false); Call(marks, "Put", false, sign.X - 25, 3f, 2, false); Call(marks, "Put", false, sign.X - 30, 3f, 3, false); Call(marks, "JoinNow", 1500f, 2f);
                var on = (Vector2)Call(marks, "SignOf", 1)!; Assert.True(Vector2.Distance(on, sign) < 0.01f, $"tick {tick}: the riders' sign stands at {on}, off the truck at {sign}");
                var two = (Vector2)Call(marks, "SignOf", 2)!; var three = (Vector2)Call(marks, "SignOf", 3)!; Assert.Equal(two, three); Assert.True(MathF.Abs(two.X - (sign.X - 25)) < 0.01f || MathF.Abs(two.X - (sign.X - 30)) < 0.01f, "the joined sign stands between its squads");
                Assert.Equal(2, (int)typeof(WarMarks).GetProperty("Signs", Any)!.GetValue(marks)!);
            }
        }
    }
}
