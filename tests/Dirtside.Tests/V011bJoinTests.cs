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

    /// <summary>Note 6: the tutorial no longer puts our squads on Hold fire at its start; they shoot from the start, as in a normal war.</summary>
    [Fact]
    public void Tutorial_squads_do_not_start_on_hold_fire()
    {
        using var war = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: 2, Bugs: 0) { Colonies = 0 }); for (var i = 0; i < 20; i++) war.Step();
        var camera = new OrbitCamera { ViewWidthMetres = 300, YawDeg = 90, PitchDeg = 50 };
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = war, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = war, Camera = camera, Setup = new PlaySetup { Tutorial = true },
            Begin = _ => { }, Quit = () => { }, Ground = _ => null, Pick = (_, _) => -1, Go = (_, _) => { },
        };
        using var t = new Tutorial(c); using var sight = new WarSight(c);
        for (var f = 0; f < 80; f++) { var input = new PlayInput { Dt = 0.05f }; sight.Update(c, input); t.Update(c, input); t.OnTick(c); war.Step(); }
        t.Restart(); for (var f = 0; f < 40; f++) { var input = new PlayInput { Dt = 0.05f }; sight.Update(c, input); t.Update(c, input); t.OnTick(c); war.Step(); }
        var g = new GroupInfo[512]; var n = war.CopyGroups(g); var squads = 0;
        for (var i = 0; i < n; i++) if (g[i].Side == Side.Humans && g[i].Kind == GroupKind.Squad && g[i].Able > 0) { squads++; Assert.False(g[i].HoldsFire, $"squad {g[i].Number + 1} holds fire in the tutorial"); }
        Assert.True(squads > 0, "no squads to look at");
    }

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
