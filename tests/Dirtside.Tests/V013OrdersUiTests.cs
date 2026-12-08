using System.Numerics;
using System.Reflection;
using Dirtside.Play;

namespace Dirtside.Tests;

/// <summary>v0.1.3 track orders, #3: a transport's sign stands for the transport, so a click on it can take it. Does-it-break check only; seen failing once with TrucksUnder
/// reading the group (docs/reports/v013-orders.md).</summary>
public class V013OrdersUiTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object? Call(object o, string name, params object?[] args) => typeof(WarMarks).GetMethod(name, Any)!.Invoke(o, args);

    [Fact]
    public void A_transport_sign_names_its_transport()
    {
        var marks = (WarMarks)Activator.CreateInstance(typeof(WarMarks), true)!; Call(marks, "Put", false, 0f, 0f, -1, true, 42); Call(marks, "JoinNow", 800f, 2f);
        var bodies = new List<int>(); Assert.Equal(1, marks.TrucksUnder(Vector2.Zero, bodies)); Assert.Equal(42, bodies[0]);
        var groups = new List<int>(); Assert.True(marks.Under(Vector2.Zero, groups, out var house)); Assert.Empty(groups); Assert.Equal(-1, house); // a click there: the transport, not "nothing"
        Call(marks, "Clear"); Call(marks, "Put", false, 0f, 0f, 3, false, 0); Call(marks, "JoinNow", 800f, 2f); bodies.Clear(); Assert.Equal(0, marks.TrucksUnder(Vector2.Zero, bodies)); // a squad's sign: no transport
    }
}
