using System.Numerics;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Paper = Dirtside.Tests.B5PanelTests.Paper;

namespace Dirtside.Tests;

/// <summary>v0.1.1, final pass: one crash check for the window side (the owner: only test for things that crash or break the program), on the rules and the play parts, never
/// the game. In one small war: a click on one man selects him alone and an order goes to him alone; the squad's card selects the whole squad and an order goes to it (A3.1);
/// Home takes the view to the ship (A3.2); T takes the man under the mouse, else a man of the squad in hand (item 10); a building dragged with the left button is put down once,
/// never as a row of copies (A3.5). The rules side is Dirtside.Sim.Tests.V011CrashTests.</summary>
public class V011CrashTests
{
    [Fact]
    public void Selection_Home_T_and_no_rows_of_copies()
    {
        using var sim = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 2, Bugs: 0, Stock: 10) { Colonies = 0 },
            BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 1, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0 }));
        for (var t = 0; t < 20; t++) sim.Step();
        Assert.True(sim.Building(sim.War.Ours, out var ship)); var home = new Vector2(ship.X, ship.Z); var origin = home; var mid = new Vector2(900, 500); var under = -1; Vector2? went = null;
        var camera = new OrbitCamera { ViewWidthMetres = 300 };
        var c = new PlayContext
        {
            Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = sim, Camera = camera, Setup = new PlaySetup(),
            Begin = _ => { }, Quit = () => { }, Ground = m => origin + (m - mid) * 0.25f, Pick = (_, _) => under, Go = (at, _) => went = at,
        };
        var hand = new PlayCamera(camera, (_, _) => 0f, 2000) { Under = _ => null }; var paper = new Paper(); var input = new PlayInput { Dt = 0.05f };
        using var sight = new WarSight(c); using var bar = new WarBar(c); using var hands = new Commands(c) { CameraHand = hand }; using var direct = new DirectPart(c) { Hand = hand };
        bool left = false;
        void Frame(Vector2? mouse = null, bool down = false, string? press = null, params string[] keys)
        {
            input.Mouse = mouse ?? mid; input.LeftPressed = down && !left; input.LeftReleased = !down && left; input.LeftDown = down; left = down; input.RightPressed = input.RightReleased = input.RightDown = false;
            input.Pressed.Clear(); input.Pressed.AddRange(keys); input.OverPanel = false;
            sight.Update(c, input); bar.Update(c, input); hands.Update(c, input); direct.Steer(c, input);
            paper.Called.Clear(); paper.Enabled.Clear(); paper.Boxes.Clear(); paper.Words.Clear(); paper.Places.Clear(); paper.Press = press; bar.Draw(c, paper); hands.Draw(c, paper);
        }
        void Tick() { sim.Step(); direct.Place(c, 1, input.Dt); direct.OnTick(c); }
        void Click(int body) { under = body; Frame(down: true); Frame(); under = -1; for (var k = 0; k < 8; k++) Frame(); }
        var g = new GroupInfo[512]; var gn = sim.CopyGroups(g); var squad = g[..gn].First(x => x.Kind == GroupKind.Squad && x.Side == Side.Humans && x.Able > 2).Number;
        var men = sim.Bodies.ToArray().Where(b => b.Act != Act.Dead && b.Side == Side.Humans && sim.GroupOf(b.Id) == squad).Select(b => b.Id).ToArray();

        // A3.1: one man clicked, one man ordered; the squad's card, the whole squad ordered.
        Click(men[0]); Assert.Single(hands.Men.ToArray()); Assert.True(c.Send!(home + new Vector2(30, 30), input), "the order to one man wasn't given"); Assert.Equal(men[0], hands.LastOrder.Man); Assert.Equal(squad, sim.GroupOf(men[0]));
        for (var k = 0; k < 12; k++) Frame(new Vector2(960, 1076)); Assert.True(hands.FirstCard is not null, "the strip of squad cards didn't come up"); var cell = hands.StripShape.Cell; var took = false;
        for (var k = 0; k < hands.StripShape.Cols && !took; k++) { var at = hands.FirstCard!.Value + new Vector2(k * cell.X + cell.X / 2, cell.Y / 2); Frame(at, true); Frame(at); took = c.Chosen.Contains(squad) && hands.Men.Length == 0; }
        Assert.True(took, "no squad card took the whole squad"); Assert.True(c.Send!(home + new Vector2(-30, 40), input)); Assert.Equal(-1, hands.LastOrder.Man); Assert.Equal(squad, hands.LastOrder.Group);

        // A3.2: Home takes the view to the ship.
        went = null; Frame(keys: c.Map["ship"]); Assert.True(went is { } h && Vector2.Distance(h, home) < 1, $"Home went to {went}, the ship stands at {home}");

        // Item 10: T takes the man under the mouse; with the squad in hand and nobody under the mouse, a man of that squad.
        var other = sim.Bodies.ToArray().First(b => b.Act != Act.Dead && b.Side == Side.Humans && b.Carrier < 0 && b.Within < 0 && sim.Kinds[b.Kind].Name.StartsWith("soldier", StringComparison.Ordinal) && sim.GroupOf(b.Id) != squad).Id;
        under = other; Frame(keys: c.Map["direct"]); Tick(); Assert.Equal(other, c.DirectBody); under = -1; Frame(keys: "Escape"); Tick(); Frame(); Assert.True(c.DirectBody < 0, "Esc didn't let go");
        c.Chosen = [squad]; Frame(keys: c.Map["direct"]); Tick(); Assert.True(c.DirectBody >= 0 && sim.GroupOf(c.DirectBody) == squad, $"T with the squad in hand took {c.DirectBody}"); Frame(keys: "Escape"); Tick(); Frame();
        c.Chosen = [];

        // A3.5: the Engineers in hand, a supply depot in hand, the left button held and dragged 50 m: one is put down, never a row.
        Vector2? spot = null; var depot = sim.BuildingKinds.First(k => k.Name == "depot").Number;
        for (var r = 60f; r < 200 && spot is null; r += 10) for (var k = 0; k < 32 && spot is null; k++)
        {
            var d = new Vector2(MathF.Cos(k * MathF.Tau / 32), MathF.Sin(k * MathF.Tau / 32)); var p = home + d * r; bool Can(Vector2 at) => sim.CanBuild(new Order(OrderKind.Build, -1, at.X, at.Y, at.X, at.Y + 10, depot)).Can;
            if (Can(p) && Can(p + new Vector2(25, 0)) && Can(p + new Vector2(50, 0))) spot = p;
        }
        Assert.True(spot is not null, "no open ground for three supply depots in a row"); origin = spot!.Value;
        int Depots() { var all = new BuildingNow[2000]; var n = sim.CopyBuildings(all); var count = 0; for (var i = 0; i < n; i++) if (all[i].Kind == depot && all[i].Side == Side.Humans && !all[i].Ruin) count++; return count; }
        var engineers = g[..gn].First(x => x.Kind == GroupKind.Engineers && x.Side == Side.Humans && x.Able > 0).Number; Click(sim.Bodies.ToArray().First(b => b.Act != Act.Dead && sim.GroupOf(b.Id) == engineers).Id);
        var before = Depots(); Frame(keys: "B"); Frame(); if (!bar.Open) Frame(keys: "B"); Assert.True(bar.Open, "B didn't open the build menu"); Frame(press: "build.depot"); Frame(); Assert.Equal(depot, c.Planning);
        Frame(mid, true); for (var k = 1; k <= 10; k++) Frame(mid + new Vector2(k * 20, 0), true); Frame(mid + new Vector2(200, 0)); for (var k = 0; k < 4; k++) { sim.Step(); Frame(); }
        Assert.Equal(before + 1, Depots());
    }
}
