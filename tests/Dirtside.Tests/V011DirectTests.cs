using System.Numerics;
using System.Reflection;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Scene;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Tests;

/// <summary>v0.1.1 (item 10, direct track): does-it-crash-or-break checks only. T takes the man under the mouse; with a squad in hand, one of its men; a rebound direct key moves him;
/// every vehicle kind (cargo truck, Sower, Construction Vehicle, Ox, howitzer tank) is taken, drives and (if armed) fires without a throw.</summary>
public class V011DirectTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static readonly string[] T = ["T"], Esc = ["Escape"];

    private sealed class Desk : IDisposable
    {
        public readonly BattleSim Sim; public readonly PlayContext C; public readonly DirectPart Part; public readonly PlayCamera Camera; public readonly PlayInput In = new() { Dt = 1 / 60f };
        public readonly HashSet<int> Chosen = []; public int Pointed = -1;
        public Desk(BattleSim sim)
        {
            Sim = sim; var camera = new OrbitCamera { ViewWidthMetres = 300 };
            C = new PlayContext
            {
                Live = new LiveContext { Gpu = null!, Renderer = null!, Meshes = null!, Sim = Sim, Camera = camera, Quality = null!, Width = 1920, Height = 1080 }, Battle = Sim, Camera = camera, Setup = new PlaySetup(),
                Begin = _ => { }, Quit = () => { }, Ground = _ => null, Pick = (_, _) => Pointed, Chosen = Chosen,
            };
            Camera = new PlayCamera(camera, Sim.Ground, Sim.HalfSize) { Under = _ => null }; Part = new DirectPart(C) { Hand = Camera };
        }
        public void Frame(string[]? pressed = null, string[]? held = null, bool fire = false)
        {
            In.Pressed.Clear(); if (pressed is not null) In.Pressed.AddRange(pressed); In.Held.Clear(); if (held is not null) foreach (var h in held) In.Held.Add(h); In.MouseMoved = default; In.LeftDown = fire;
            Part.Steer(C, In); Sim.Step(); Part.Place(C, 1, In.Dt); Part.OnTick(C);
        }
        public bool Where(int id, out Vector2 at) { foreach (ref readonly var b in Sim.Bodies) if (b.Id == id) { at = new((float)b.X, (float)b.Z); return true; } at = default; return false; }
        public void Dispose() { Part.Dispose(); Sim.Dispose(); }
    }

    private static Desk Battle()
    {
        var d = new Desk(new BattleSim(new BattleSetup(3, 120, 40, BattleField.Barrows(3), 2) { Gathered = true })); for (var t = 0; t < 20; t++) d.Sim.Step(); return d;
    }

    /// <summary>A soldier of ours on foot, outside the given group (or any group: -2).</summary>
    private static int Soldier(Desk d, int notOf)
    {
        var kinds = d.Sim.Kinds;
        foreach (ref readonly var b in d.Sim.Bodies) if (b.Side == Side.Humans && b.Act != Act.Dead && b.Carrier < 0 && b.Within < 0 && kinds[b.Kind].Name.StartsWith("soldier", StringComparison.Ordinal) && d.Sim.GroupOf(b.Id) != notOf) return b.Id;
        throw new InvalidOperationException("no soldier");
    }

    private static int Squad(Desk d) { var g = new GroupInfo[256]; var n = d.Sim.CopyGroups(g); return g[..n].First(x => x.Side == Side.Humans && x.Kind == GroupKind.Squad && x.Able > 2).Number; }

    [Fact]
    public void TTakesTheManUnderTheMouse()
    {
        using var d = Battle(); var squad = Squad(d); d.Chosen.Add(squad); var him = Soldier(d, squad); d.Pointed = him;
        d.Frame(T); Assert.Equal(him, d.C.DirectBody); Assert.Equal(him, d.Sim.Steering().Body);
    }

    [Fact]
    public void TWithASquadInHandTakesAManOfThatSquad()
    {
        using var d = Battle(); var squad = Squad(d); d.Chosen.Add(squad);
        for (var k = 0; k < 6; k++)
        {
            d.Frame(T); var body = d.Sim.Steering().Body; Assert.True(body >= 0, "T took nobody"); Assert.Equal(squad, d.Sim.GroupOf(body)); Assert.Equal(body, d.C.DirectBody);
            d.Frame(Esc); Assert.Equal(-1, d.Sim.Steering().Body);
        }
    }

    [Fact]
    public void AReboundForwardKeyMovesTheMan()
    {
        using var d = Battle(); var squad = Squad(d); d.Chosen.Add(squad); d.C.Map.Use(false, new Dictionary<string, string> { ["direct.forward"] = "I" });
        d.Frame(T); var id = d.Sim.Steering().Body; Assert.True(id >= 0); Assert.True(d.Where(id, out var from));
        for (var f = 0; f < 40; f++) d.Frame(held: ["W"]); Assert.True(d.Where(id, out var still)); Assert.True(Vector2.Distance(from, still) < 0.5f, "W still walks him after forward went to I");
        for (var f = 0; f < 60; f++) d.Frame(held: ["I"]); Assert.True(d.Where(id, out var to)); Assert.True(Vector2.Distance(still, to) > 1, $"I (forward) moved him {Vector2.Distance(still, to):0.00} m");
    }

    [Fact]
    public void EveryVehicleKindIsTakenDrivesAndFires()
    {
        var sim = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1200, Squads: 3, Bugs: 100), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float> { ["war.start.iron"] = 4000, ["war.start.workers"] = 12 }), 2);
        using var d = new Desk(sim); for (var t = 0; t < 20; t++) sim.Step();
        var w = Field(sim, "_w"); ((HashSet<string>)Field(w, "Known")).Add("howitzer_tank"); Assert.True(sim.Building(sim.War.Ours, out var ship));
        var works = Call(sim, "Place", sim.BuildingKinds.First(k => k.Name == "gun_works").Number, ship.X - 70, ship.Z - 80, 0f, 1f)!; var recipe = works.GetType().GetField("Recipe", Any)!;
        foreach (var shown in new[] { "Sower", "Howitzer tank", "Battle tank (Ox)" }) { recipe.SetValue(works, sim.Recipes.First(r => r.Shown == shown).Number); Call(sim, "RaiseVehicle", works); for (var t = 0; t < 12; t++) sim.Step(); }
        Call(sim, "RaisePlough", Field(w, "Ship")); for (var t = 0; t < 40; t++) sim.Step();

        var kinds = sim.Kinds; var wanted = new (string Name, string Kind, byte Look, bool Armed)[] { ("cargo truck", "truck", 0, false), ("Sower", "truck", 1, true), ("Construction Vehicle", "plough", 0, false), ("Ox", "battle_tank", 0, true), ("howitzer tank", "howitzer_tank", 0, true) };
        foreach (var (name, kind, look, armed) in wanted)
        {
            var id = -1; foreach (ref readonly var b in sim.Bodies) if (b.Side == Side.Humans && b.Act != Act.Dead && kinds[b.Kind].Name == kind && b.Look == look) { id = b.Id; break; }
            Assert.True(id >= 0, $"no {name} in the war: {works.GetType().GetField("Why", Any)!.GetValue(works)}"); d.Pointed = id;
            d.Frame(T); Assert.True(d.Sim.Steering().Body == id, $"T didn't take the {name}: {d.Sim.Steering().Why}"); Assert.Equal(id, d.C.DirectBody);
            var fastest = 0f; for (var f = 0; f < 120; f++) { d.Frame(held: ["W"]); fastest = MathF.Max(fastest, d.Sim.Steering().Speed); }
            Assert.True(fastest > 0.3f, $"the {name} didn't drive (fastest {fastest:0.00} m/s)");
            if (armed) for (var f = 0; f < 60; f++) d.Frame(fire: f % 2 == 0); // held and pulled: it fires as its rules allow, and nothing throws
            d.Frame(T); d.Frame(Esc); Assert.Equal(-1, d.Sim.Steering().Body); d.Pointed = -1;
        }
    }
}
