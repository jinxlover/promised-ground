using System.Reflection;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Desk = Dirtside.Tests.B5PanelTests.Desk;

namespace Dirtside.Tests;

/// <summary>v011b join (the tutorial-run notes left open by the tracks): crash and break checks only, never the game. Each was seen failing once (docs/reports/v011b-join.md).</summary>
public class V011bJoinTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    /// <summary>Note 38: Ctrl+1 on one man makes a squad named by its own number (Squad 14); the line says it is on key 1, and its card knows key 1.</summary>
    [Fact]
    public void A_squad_made_with_ctrl_1_says_and_shows_key_1()
    {
        using var d = new Desk(); var man = d.Man(d.Rifles.Number, b => b.Role == 0).Id; d.Click(man);
        d.I.Ctrl = true; d.Frame(keys: "1"); d.I.Ctrl = false; d.Frame(); d.Sim.Step(); d.Frame();
        var made = Assert.Single(d.Hands.Chosen); Assert.NotEqual(d.Rifles.Number, made);
        var said = (string)typeof(Commands).GetField("_said", Any)!.GetValue(d.Hands)!; Assert.Contains("on key 1", said);
        Assert.Equal(1, (int)typeof(Commands).GetMethod("KeyOf", Any)!.Invoke(d.Hands, [made])!);
        Assert.Equal(-1, (int)typeof(Commands).GetMethod("KeyOf", Any)!.Invoke(d.Hands, [d.Engineers.Number])!);
        for (var k = 0; k < 4; k++) d.FrameAt(new System.Numerics.Vector2(900, 1075)); // the strip up, its cards drawn with the key
    }
}
