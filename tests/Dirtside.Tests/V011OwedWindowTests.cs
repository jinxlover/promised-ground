using System.Numerics;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Paper = Dirtside.Tests.B5PanelTests.Paper;

namespace Dirtside.Tests;

/// <summary>v0.1.1 owed-window: crash checks for the window side (the owner: only test for things that crash or break the program), on the rules and the play parts, never
/// the game. A cargo truck is selected with a click and gets its own panel (Move, Stop, Back to work); Move and a right click send it and it waits, Back to work (End) frees it,
/// T drives it. Shift+order to one man queues: the second order waits until he is there, then he goes on; an order without Shift drops the queue.</summary>
public class V011OwedWindowTests
{
    private sealed class Desk : IDisposable
    {
        public readonly BattleSim Sim; public readonly PlayContext C; public readonly Commands Hands; public readonly DirectPart Direct; public readonly Paper Paper = new(); public readonly PlayInput I = new() { Dt = 0.05f };
        public readonly Vector2 Mid = new(900, 500); public Vector2 Origin; public int Under = -1; private bool _left;
        public Desk()
        {
            Sim = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1000, Squads: 2, Bugs: 0, Stock: 10) { Colonies = 0 },
                BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.engineers"] = 1, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0 }));
            for (var t = 0; t < 20; t++) Sim.Step(); Assert.True(Sim.Building(Sim.War.Ours, out var ship)); Origin = new Vector2(ship.X, ship.Z);
            var camera = new OrbitCamera { ViewWidthMetres = 300 }; C = new PlayContext
            {
                Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = Sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = Sim, Camera = camera, Setup = new PlaySetup(),
                Begin = _ => { }, Quit = () => { }, Ground = m => Origin + (m - Mid) * 0.25f, Pick = (_, _) => Under, Go = (_, _) => { },
            };
            var hand = new PlayCamera(camera, (_, _) => 0f, 2000) { Under = _ => null }; Hands = new Commands(C) { CameraHand = hand }; Direct = new DirectPart(C) { Hand = hand };
        }
        /// <summary>The mouse where this map point is (the test's Ground is a plain scale).</summary>
        public Vector2 Screen(Vector2 map) => Mid + (map - Origin) * 4;
        public void Frame(Vector2? mouse = null, bool down = false, bool right = false, bool shift = false, string? press = null, params string[] keys)
        {
            I.Mouse = mouse ?? Mid; I.LeftPressed = down && !_left; I.LeftReleased = !down && _left; I.LeftDown = down; _left = down; I.RightPressed = right; I.RightDown = right; I.RightReleased = false; I.Shift = shift;
            I.Pressed.Clear(); I.Pressed.AddRange(keys); I.OverPanel = false; Hands.Update(C, I); Direct.Steer(C, I);
            Paper.Called.Clear(); Paper.Enabled.Clear(); Paper.Boxes.Clear(); Paper.Words.Clear(); Paper.Places.Clear(); Paper.Press = press; Hands.Draw(C, Paper);
        }
        public void Click(int body, bool shift = false) { Under = body; Frame(down: true, shift: shift); Frame(shift: shift); Under = -1; for (var k = 0; k < 8; k++) Frame(); }
        public void Tick() { Sim.Step(); Direct.Place(C, 1, I.Dt); Direct.OnTick(C); }
        public BodyView Body(int id) => Sim.Bodies.ToArray().First(b => b.Id == id);
        public void Dispose() { Hands.Dispose(); Direct.Dispose(); Sim.Dispose(); }
    }

    [Fact]
    public void A_cargo_truck_has_its_own_panel_and_waits_on_the_players_word()
    {
        using var d = new Desk(); var truckKind = d.Sim.Kinds.Select((k, i) => (k, i)).First(x => x.k.Name == "truck").i;
        var truck = d.Sim.Bodies.ToArray().First(b => b.Kind == truckKind && b.Side == Side.Humans && b.Role == 15 && b.Look != 1 && b.Act != Act.Dead && d.Sim.GroupOf(b.Id) < 0).Id;
        d.Click(truck); Assert.Equal(Commands.PanelKind.Truck, d.Hands.Panel); Assert.Equal([truck], d.Hands.Trucks.ToArray());
        Assert.Equal(["order.move", "order.stop", "order.work"], Commands.ButtonsOf(Commands.PanelKind.Truck)); foreach (var n in Commands.ButtonsOf(Commands.PanelKind.Truck)) Assert.Contains(n, d.Paper.Called);
        Assert.Contains("order.work", d.Paper.Called); Assert.False(d.Sim.TruckWaits(truck), "a truck nobody told waits");

        // M, then a click: it drives there and waits.
        var start = d.Body(truck); var spot = new Vector2((float)start.X, (float)start.Z) + new Vector2(40, 30);
        d.Frame(keys: d.C.Map["move"]); d.Frame(d.Screen(spot), down: true); d.Frame(d.Screen(spot));
        Assert.Equal((OrderKind.Move, -1, truck), (d.Hands.LastOrder.Kind, d.Hands.LastOrder.Group, d.Hands.LastOrder.Man)); Assert.True(d.Sim.TruckWaits(truck), "Move didn't put the truck on the player's word");
        for (var t = 0; t < 400; t++) d.Sim.Step(); var now = d.Body(truck); var off = Vector2.Distance(new Vector2((float)now.X, (float)now.Z), spot);
        Assert.True(off < 12, $"the truck is {off:0} m from where it was sent"); Assert.True(d.Sim.TruckWaits(truck));

        // A right click sends it too; Stop on the panel: it waits where it is; End: back to work.
        var spot2 = spot + new Vector2(-30, 10); d.Frame(d.Screen(spot2), right: true); Assert.Equal(spot2.X, d.Hands.LastOrder.X, 1); d.Frame();
        d.Frame(press: "order.stop"); Assert.Equal(OrderKind.Stop, d.Hands.LastOrder.Kind); Assert.True(d.Sim.TruckWaits(truck)); d.Frame(); Assert.Contains("order.work", d.Paper.Enabled);
        d.Frame(keys: d.C.Map["work"]); Assert.Equal(OrderKind.Auto, d.Hands.LastOrder.Kind); Assert.False(d.Sim.TruckWaits(truck), "Back to work didn't give the truck back to the hauling");
        for (var t = 0; t < 40; t++) d.Sim.Step();

        // T drives the truck in hand.
        d.Frame(keys: d.C.Map["direct"]); d.Tick(); Assert.Equal(truck, d.C.DirectBody); d.Frame(keys: "Escape"); d.Tick(); d.Frame(); Assert.True(d.C.DirectBody < 0, "Esc didn't let go");

        // Anything else taken: the trucks let go.
        var man = d.Sim.Bodies.ToArray().First(b => b.Act != Act.Dead && b.Side == Side.Humans && d.Sim.Kinds[b.Kind].Name.StartsWith("soldier", StringComparison.Ordinal) && d.Sim.GroupOf(b.Id) >= 0).Id;
        d.Click(man); Assert.Empty(d.Hands.Trucks.ToArray()); Assert.NotEqual(Commands.PanelKind.Truck, d.Hands.Panel);

        // review: the idle-squad key with a truck in hand takes the squad and lets the truck go.
        d.Click(truck); Assert.Equal([truck], d.Hands.Trucks.ToArray()); d.Frame(keys: d.C.Map["idle.squad"]); d.Frame();
        Assert.Empty(d.Hands.Trucks.ToArray()); Assert.Equal(Commands.PanelKind.Squad, d.Hands.Panel);
    }

    [Fact]
    public void Shift_order_to_one_man_queues_as_a_squads_does()
    {
        using var d = new Desk(); var g = new GroupInfo[512]; var gn = d.Sim.CopyGroups(g); var squad = g[..gn].First(x => x.Kind == GroupKind.Squad && x.Side == Side.Humans && x.Able > 2).Number;
        var man = d.Sim.Bodies.ToArray().First(b => b.Act != Act.Dead && b.Side == Side.Humans && d.Sim.GroupOf(b.Id) == squad).Id; var at = d.Body(man); var here = new Vector2((float)at.X, (float)at.Z);
        var a = here + new Vector2(14, 0); var b = here + new Vector2(14, 22);
        d.Click(man); Assert.Single(d.Hands.Men.ToArray());
        d.Frame(keys: d.C.Map["move"]); d.Frame(d.Screen(a), down: true); d.Frame(d.Screen(a)); Assert.Equal(man, d.Hands.LastOrder.Man); Assert.Equal(0, d.Hands.QueuedFor(man));
        d.Frame(shift: true, keys: d.C.Map["move"]); d.Frame(d.Screen(b), down: true, shift: true); d.Frame(d.Screen(b), shift: true); Assert.Equal(1, d.Hands.QueuedFor(man)); // Shift: it waits
        for (var t = 0; t < 120; t++) d.Frame(); Assert.Equal(1, d.Hands.QueuedFor(man)); // review: the war paused (no steps) for 6 s of window time: the queued order still waits
        var went = false; for (var t = 0; t < 900 && !went; t++) { d.Sim.Step(); d.Frame(); went = d.Hands.QueuedFor(man) == 0; }
        Assert.True(went, "the queued order never went to him"); var there = false;
        for (var t = 0; t < 900 && !there; t++) { d.Sim.Step(); d.Frame(); var p = d.Body(man); there = Vector2.Distance(new Vector2((float)p.X, (float)p.Z), b) < 4; }
        Assert.True(there, "he never got to the queued spot"); Assert.Equal(squad, d.Sim.GroupOf(man));

        // Queued again, then an order without Shift: the queue is gone.
        d.Frame(keys: d.C.Map["move"]); d.Frame(d.Screen(a), down: true); d.Frame(d.Screen(a)); d.Frame(shift: true, keys: d.C.Map["move"]); d.Frame(d.Screen(here), down: true, shift: true); d.Frame(d.Screen(here), shift: true);
        Assert.Equal(1, d.Hands.QueuedFor(man)); d.Frame(keys: d.C.Map["stop"]); d.Frame(); Assert.Equal(0, d.Hands.QueuedFor(man));
    }
}
