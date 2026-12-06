using System.Numerics;
using System.Reflection;
using Dirtside.Play;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Desk = Dirtside.Tests.B5PanelTests.Desk;

namespace Dirtside.Tests;

/// <summary>v0.1.1, track select (A3.1, A3.3, notes 10, 24, item 11, item 4): crash and break checks only, in the B5PanelTests Desk rig. How it plays is the owner's to judge.
/// Each was seen failing once with its part broken on purpose (docs/reports/v011-select.md).</summary>
public class V011SelectTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static int Squads(Desk d) => d.Groups(GroupKind.Squad).Length + d.Groups(GroupKind.Engineers).Length;
    private static Vector2 At(Desk d, int body) { foreach (ref readonly var b in d.Sim.Bodies) if (b.Id == body) return new((float)b.X, (float)b.Z); throw new InvalidOperationException("no such body"); }
    private static void Steps(Desk d, int n) { for (var i = 0; i < n; i++) d.Sim.Step(); }
    private static int[] MenOf(Desk d, int group) => d.Sim.Bodies.ToArray().Where(b => b.Act != Act.Dead && b.Side == Side.Humans && d.Sim.GroupOf(b.Id) == group).Select(b => b.Id).ToArray();

    /// <summary>Raises the strip of squad cards (the mouse at the bottom of the window) and clicks the card of that group.</summary>
    private static void ClickCard(Desk d, int group)
    {
        var bottom = new Vector2(960, 1076); for (var k = 0; k < 12; k++) d.FrameAt(bottom);
        Assert.True(d.Hands.FirstCard is not null, "the strip didn't come up"); var cell = d.Hands.StripShape.Cell;
        for (var k = 0; k < d.Hands.StripShape.Cols; k++)
        {
            var at = d.Hands.FirstCard!.Value + new Vector2(k * cell.X + cell.X / 2, cell.Y / 2); d.FrameAt(at, true); d.FrameAt(at); if (d.Hands.Chosen.Contains(group) && d.Hands.Men.Length == 0) return;
        }
        Assert.Fail($"no card on the strip took group {group}");
    }

    /// <summary>A click on one man, then an order: he alone goes, his mates stay, and no squad is made: he is still in his squad. Then the squad's card and an order: the whole squad goes,
    /// that man with it (the next order to his whole squad brings him back).</summary>
    [Fact]
    public void One_man_takes_the_order_alone_and_the_squad_icon_takes_the_whole_squad()
    {
        using var d = new Desk(); var squad = d.Rifles.Number; var man = d.Man(squad, b => b.Role == 0).Id; var mates = MenOf(d, squad).Where(id => id != man).ToArray(); var squads = Squads(d);
        d.Click(man); Assert.Single(d.Hands.Men.ToArray()); var from = At(d, man); var to = from + new Vector2(30, 6); var was = mates.Select(id => At(d, id)).ToArray();
        Assert.True(d.C.Send!(to, d.I), "the order wasn't given"); Assert.Equal(man, d.Hands.LastOrder.Man); Steps(d, 300);
        Assert.True(Vector2.Distance(At(d, man), to) < 4, $"the man ordered alone is {Vector2.Distance(At(d, man), to):0.0} m from where he was sent");
        for (var k = 0; k < mates.Length; k++) Assert.True(Vector2.Distance(At(d, mates[k]), was[k]) < 10, "a mate went with the man ordered alone");
        Assert.Equal(squads, Squads(d)); Assert.Equal(squad, d.Sim.GroupOf(man)); // not split off

        ClickCard(d, squad); var there = from + new Vector2(-10, 40); Assert.True(d.C.Send!(there, d.I)); Assert.Equal(-1, d.Hands.LastOrder.Man); Assert.Equal(squad, d.Hands.LastOrder.Group); Steps(d, 500);
        var g = d.Groups(GroupKind.Squad).Single(x => x.Number == squad); Assert.True(Vector2.Distance(new(g.X, g.Z), there) < 10, $"the squad is {Vector2.Distance(new(g.X, g.Z), there):0.0} m from where its card sent it");
        Assert.True(Vector2.Distance(At(d, man), there) < 25, "the man ordered alone didn't come back into his squad's order"); Assert.Equal(squads, Squads(d));
    }

    /// <summary>Ctrl+number on single men still makes a squad of them; a double tap of that number brings the view to them (item 4).</summary>
    [Fact]
    public void Ctrl_number_makes_a_squad_and_a_double_tap_looks_at_it()
    {
        using var d = new Desk(); var man = d.Man(d.Rifles.Number, b => b.Role == 0).Id; var squads = Squads(d); d.Click(man);
        d.I.Ctrl = true; d.Frame(keys: "3"); d.I.Ctrl = false; d.Frame(); d.Sim.Step(); d.Frame();
        Assert.Equal(squads + 1, Squads(d)); var made = Assert.Single(d.Hands.Chosen); Assert.NotEqual(d.Rifles.Number, made); var mine = MenOf(d, made); Assert.Single(mine); // he is copied into the new squad (a new body Id)
        d.C.Camera.Focus = new Vector3(-600, 0, -600); d.Frame(keys: "3"); d.Frame(keys: "3"); var at = At(d, mine[0]);
        Assert.True(MathF.Abs(d.C.Camera.Focus.X - at.X) < 5 && MathF.Abs(d.C.Camera.Focus.Z - at.Y) < 5, "a double tap of 3 didn't bring the view to the squad");
    }

    /// <summary>T takes the man clicked, not the first in hand: click one man, Shift+click another with a higher number.</summary>
    [Fact]
    public void T_takes_the_clicked_man()
    {
        using var d = new Desk(); var men = MenOf(d, d.Rifles.Number).Order().ToArray(); d.Click(men[0]); d.I.Shift = true; d.Click(men[^1]); d.I.Shift = false;
        Assert.Equal(2, d.Hands.Men.Length); Assert.Equal(men[^1], d.C.ChosenMan);
    }

    /// <summary>No squad label speaks of ammunition or nerve (note 24).</summary>
    [Fact]
    public void No_squad_label_says_ammunition_or_steady()
    {
        using var d = new Desk(); d.Frame(); var label = typeof(Commands).GetMethod("Label", Any)!; var n = (int)typeof(Commands).GetField("_n", Any)!.GetValue(d.Hands)!; Assert.True(n >= 5);
        for (var i = 0; i < n; i++) { var text = (string)label.Invoke(d.Hands, [i])!; foreach (var word in (string[])["ammunition", "steady", "uneasy", "shaken", "breaking", "%"]) Assert.DoesNotContain(word, text); }
        d.Click(d.Man(d.Rifles.Number).Id); ClickCard(d, d.Rifles.Number); d.Frame(); Assert.NotEmpty(d.Paper.Words); foreach (var w in d.Paper.Words) Assert.DoesNotContain("ammunition", w);
    }

    /// <summary>The command panel table of docs/CONTRACTS.md (v0.1.1), as the rules really take it (docs/reports/v011-select.md): the buttons of each kind, in order.</summary>
    private static readonly Dictionary<Commands.PanelKind, string[]> Table = new()
    {
        [Commands.PanelKind.Squad] = ["order.move", "order.attack", "order.stop", "order.hold", "order.holdfire", "order.patrol", "order.back", "order.trench", "order.build", "order.join", "order.part", "order.commander"],
        [Commands.PanelKind.Engineers] = ["order.move", "order.attack", "order.stop", "order.hold", "order.build", "order.deconstruct"],
        [Commands.PanelKind.Plough] = ["order.move", "order.stop", "order.hold", "order.build", "order.deconstruct"],
        [Commands.PanelKind.Workers] = ["order.build", "order.deconstruct"],
        [Commands.PanelKind.Sower] = ["order.move", "order.stop", "order.hold", "order.firemission", "order.holdfire"],
        [Commands.PanelKind.Tank] = ["order.move", "order.attack", "order.stop", "order.hold", "order.holdfire"],
        [Commands.PanelKind.GunTank] = ["order.move", "order.stop", "order.hold", "order.fire", "order.holdfire"],
        [Commands.PanelKind.Guns] = ["order.fire", "order.stop", "order.holdfire"],
    };

    /// <summary>Each kind in hand shows its own panel: the buttons of its row in the table (docs/CONTRACTS.md), no other order buttons.</summary>
    [Fact]
    public void Each_panel_kind_shows_its_table_row()
    {
        using var d = new Desk(); var p = d.Paper;
        void Is(Commands.PanelKind kind) { Assert.Equal(kind, d.Hands.Panel); var shown = p.Called.Where(n => n.StartsWith("order.", StringComparison.Ordinal)).ToHashSet(); Assert.Equal(Table[kind].Order(), shown.Order()); Assert.Equal(Table[kind], Commands.ButtonsOf(kind)); }
        d.Click(d.Man(d.Rifles.Number, b => b.Role == 0).Id); Is(Commands.PanelKind.Squad); Assert.Contains("formation.line", p.Called);
        d.Click(d.Man(d.Engineers.Number).Id); Is(Commands.PanelKind.Engineers); Assert.DoesNotContain("formation.line", p.Called);
        d.Click(d.Man(d.Plough.Number).Id); Is(Commands.PanelKind.Plough);
        d.Click(d.Sim.Bodies.ToArray().First(b => b.Side == Side.Humans && b.Role == 14 && b.Act != Act.Dead).Id); Is(Commands.PanelKind.Workers);
        d.Click(d.Man(d.Mortars.Number).Id); Is(Commands.PanelKind.Guns);
        d.Click(d.Man(d.Armed.Number).Id); Is(Commands.PanelKind.Tank);
        d.Riding(true); for (var k = 0; k < 12; k++) d.Frame(); Is(Commands.PanelKind.Sower);
        d.Riding(true, "howitzer_tank"); for (var k = 0; k < 12; k++) d.Frame(); Is(Commands.PanelKind.GunTank);
        foreach (var kind in Enum.GetValues<Commands.PanelKind>()) Assert.Equal(kind == Commands.PanelKind.None, Commands.ButtonsOf(kind).Length == 0);
    }

    /// <summary>Item 11: with the strip up, its cards are drawn inside the strip's own place, on the window.</summary>
    [Fact]
    public void The_strips_cards_draw_while_it_is_up()
    {
        using var d = new Desk(); for (var k = 0; k < 12; k++) d.FrameAt(new Vector2(960, 1076)); Assert.True(d.Hands.FirstCard is not null, "the strip didn't come up");
        var strip = d.Paper.Places["squads.strip"]; Assert.True(strip.W <= 1080 && strip.Y >= 0, $"the strip is named off the window: {strip}");
        var cards = d.Paper.Boxes.Count(b => b.X >= strip.X - 1 && b.Z <= strip.Z + 1 && b.Y >= strip.Y - 3 && b.W <= strip.W + 3 && b.W <= 1080);
        Assert.True(cards >= d.Hands.StripShape.Cols * 2, $"only {cards} boxes drawn in the strip for {d.Hands.StripShape.Cols} cards");
    }

    /// <summary>Note 10: three Engineer teams; team 2 falls; team 3 is still "Engineer team 3".</summary>
    [Fact]
    public void An_engineer_team_keeps_its_number()
    {
        using var d = new Desk(engineers: 3); d.Frame(); var name = typeof(Commands).GetMethod("NameOf", Any)!; string Name(GroupInfo g) => (string)name.Invoke(d.Hands, [g])!;
        var teams = d.Groups(GroupKind.Engineers).OrderBy(g => g.Number).ToArray(); Assert.Equal(3, teams.Length); Assert.Equal(["Engineer team 1", "Engineer team 2", "Engineer team 3"], teams.Select(Name));
        var b = (Array)typeof(BattleSim).GetField("_b", Any)!.GetValue(d.Sim)!; for (var i = 0; i < b.Length; i++)
        {
            var one = b.GetValue(i)!; var id = (int)one.GetType().GetField("Id")!.GetValue(one)!; if (d.Sim.GroupOf(id) != teams[1].Number) continue; one.GetType().GetField("Act")!.SetValue(one, Act.Dead); b.SetValue(one, i);
        }
        Steps(d, 10); d.Frame(); d.Frame(); var left = d.Groups(GroupKind.Engineers); Assert.DoesNotContain(left, g => g.Number == teams[1].Number);
        Assert.Equal("Engineer team 3", Name(left.Single(g => g.Number == teams[2].Number)));
    }
}
