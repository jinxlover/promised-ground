using System.Numerics;
using System.Reflection;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 5, the plough track (item 35): the Plough digs scoop by scoop. Does-it-break checks only, nothing about balance: a stretch is laid at each bite and finished; its
/// spoil bank is found by the cover lookup; the arm's reading is NaN when stowed and a finite phase while digging, through a save and load; under Hold it never backs off.</summary>
public class B5PloughTests : IDisposable
{
    private static readonly SaveInfo Info = new("test", "own", new DateTime(2026, 12, 6), 1, "", "test");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside plough tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }
    private string New(string name) { Directory.CreateDirectory(_folder); return Path.Combine(_folder, name); }

    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static Structure Place(BattleSim s, string kind, float x, float z, float built = 0) => (Structure)typeof(BattleSim).GetMethod("Place", Any)!.Invoke(s, [WarTests.Kind(s, kind), x, z, 0f, built])!;

    /// <summary>A war with no Engineers and a Plough just made at the ship (its crew from idle workers): the war, the ship, the Plough's squad number and its body's place.</summary>
    private static (BattleSim S, BuildingNow Ship, int Group, int Truck) WithPlough()
    {
        var n = new Dictionary<string, float> { ["war.start.engineers"] = 0, ["war.start.mortars"] = 0, ["war.start.howitzers"] = 0, ["war.steady.landed"] = 0, ["war.builders.kit"] = 0, ["war.start.iron"] = 400,
            ["war.start.copper"] = 200, ["war.start.food"] = 200, ["war.makes.plough.seconds"] = 1 };
        var s = BattleSim.NewWar(5, new WarSetup(Half: 1500, Apart: 2400, Squads: 0, Bugs: 60, Works: false), BattleNumbers.Own(0, 0).Make(n)); s.Building(s.War.Ours, out var ship);
        Field<WarState>(s, "_w").Known.Add("steelmaking"); Field<WarState>(s, "_w").Known.Add("ploughs"); Field<WarState>(s, "_w").Ship.Has[(int)Good.Steel] += 30; /* v0.1.1 (A5): it costs steel */ s.Give(new Order(OrderKind.Make, ship.Number, What: s.Makes.First(m => m.Name == "plough").Number));
        var g = new GroupInfo[512]; for (var i = 0; i < 400; i++)
        {
            s.Step(); var c = s.CopyGroups(g); for (var k = 0; k < c; k++) if (g[k].Kind == GroupKind.Plough && g[k].Able > 0) { var q = Field<Squad[]>(s, "_squads")[g[k].Number]; if (q.Truck >= 0) return (s, ship, g[k].Number, q.Truck); }
        }
        s.Dispose(); throw new Xunit.Sdk.XunitException("no Plough was made");
    }

    /// <summary>A 10 m trench line (one stretch) 50 m from the ship, along +X.</summary>
    private static Structure Line(BattleSim s, BuildingNow ship) { var line = Place(s, "trench_line", ship.X - 45, ship.Z + 50); line.Long = 10; line.Yaw = MathF.PI / 2; return line; }

    private static bool Bit(BattleSim s, int id) { foreach (var h in s.Happenings) if (h.Kind == HappeningKind.Plough && h.What == 1 && h.Body == id) return true; return false; }

    /// <summary>Alone on a 10 m line it digs it scoop by scoop: the dug metres grow only in the ticks the scoop bites (laid at once: the ground is cut then), never in between, and it
    /// is finished. Break it once: put the work back on the half second (no PloughDig at the bite).</summary>
    [Fact]
    public void LaysAtEachBiteAndFinishes()
    {
        var (s, ship, _, truck) = WithPlough(); using var _s = s; var b = Field<Body[]>(s, "_b"); var id = b[truck].Id; var line = Line(s, ship);
        var bites = 0; var grew = 0; var was = line.Laid;
        for (var i = 0; i < 180 * ISimView.TicksPerSecond && line.Built < 1; i++)
        {
            s.Step(); var bit = Bit(s, id); if (bit) bites++;
            if (line.Laid > was + 1e-3f) { Assert.True(bit, $"the line grew from {was:0.0} to {line.Laid:0.0} m in a tick with no bite"); grew++; } was = line.Laid;
        }
        Assert.True(line.Built >= 1, $"the line is {line.Built:P0} dug after {bites} bites; the Plough at {b[truck].X:0},{b[truck].Z:0}, the line at {line.X:0},{line.Z:0}");
        Assert.True(grew >= 3 && bites >= grew, $"{grew} bites laid the line ({bites} bites in all): it should be dug scoop by scoop");
        Assert.True(MathF.Abs(line.Laid - 10) < 0.01f, $"{line.Laid} m laid of 10");
    }

    /// <summary>Its spoil is dumped at the back, toward base, and is a bank: the cover lookup (formSnap, self-care) finds the spoil bank, not the trench, from beyond it. Break it once:
    /// leave out the spoil bank at the dump.</summary>
    [Fact]
    public void SpoilBankIsCover()
    {
        var (s, ship, _, _) = WithPlough(); using var _s = s; var line = Line(s, ship);
        for (var i = 0; i < 180 * ISimView.TicksPerSecond && line.Built < 1; i++) s.Step(); for (var i = 0; i < 3 * ISimView.TicksPerSecond; i++) s.Step(); // the last dump
        Assert.True(line.Built >= 1, "the line wasn't dug");
        var toShip = MathF.Sign(ship.Z - line.Z); var o = s.Data.Plough.Spoil![0]; var bank = Field<WarState>(s, "_w").Buildings.FirstOrDefault(x => x != line && x.Long > 0 && s.Data.Buildings[x.Kind].Does == Purpose.Bank);
        Assert.True(bank is { Built: >= 1, Laid: > 0 }, "no spoil bank was laid");
        Assert.True(MathF.Abs(bank!.Z - (line.Z + toShip * o)) < 0.2f, $"the spoil bank is at z {bank.Z:0.0}, the line at {line.Z:0.0}, the ship at {ship.Z:0}: not {o} m out toward base");
        var from = new Vector2(line.X, line.Z + toShip * (o + 4)); var face = new Vector2(0, -toShip); // a man beyond the spoil, facing away from base
        Assert.True(s.CoverNear(from.X, from.Y, 12, face, out var at), "the cover lookup found nothing");
        Assert.True(MathF.Abs(at.Y - (line.Z + toShip * (o + 1.5f))) < 0.3f, $"the cover lookup chose {at} (the trench is at z {line.Z:0.0}), not behind the spoil bank");
    }

    /// <summary>The arm's reading (BodyView.AimPitch): NaN from the raise (stowed; 0 would be the start of a scoop) and still NaN after a save and load; while it digs, a finite phase
    /// and reach that a save and load keep, and the scoop goes on to its next bite. Break it once: leave the raise's AimPitch at 0.</summary>
    [Fact]
    public void ArmReadingThroughRaiseSaveAndLoad()
    {
        var (s, ship, _, truck) = WithPlough(); using var _s = s; var b = Field<Body[]>(s, "_b"); var t = truck - (int)typeof(BattleSim).GetProperty("FirstTruck", Any)!.GetValue(s)!;
        Assert.True(float.IsNaN(b[truck].AimPitch), $"a new Plough's arm reads {b[truck].AimPitch}: it should be stowed (NaN)");
        var stowed = New("stowed.war"); WarSave.Take(s, Info).Write(stowed); using (var l = WarSave.Load(stowed)) Assert.True(float.IsNaN(Field<Body[]>(l, "_b")[truck].AimPitch), "a stowed arm came back as a number");
        var line = Line(s, ship); var digging = false;
        for (var i = 0; i < 120 * ISimView.TicksPerSecond && !digging; i++) { s.Step(); var r = Field<WarState>(s, "_w").Rides[t]; digging = float.IsFinite(b[truck].AimPitch) && r.ArmPhase is > 0.1f and < 0.3f; }
        Assert.True(digging, "the Plough never began a scoop");
        var v = b[truck].AimPitch; var n = MathF.Floor(v); var phase = v - n; var reach = ((int)n & 63) / 4f; Assert.True(float.IsFinite(v) && phase is >= 0 and < 1 && reach is > 1 and < 12, $"the arm reads {v}");
        var file = New("digging.war"); WarSave.Take(s, Info).Write(file);
        using var loaded = WarSave.Load(file); var lb = Field<Body[]>(loaded, "_b"); var lr = Field<WarState>(loaded, "_w").Rides[t];
        Assert.Equal(v, lb[truck].AimPitch); Assert.Equal(Field<WarState>(s, "_w").Rides[t].ArmPhase, lr.ArmPhase); Assert.True(float.IsFinite(lr.AimYaw), "the deck's bearing was lost");
        var bit = false; for (var i = 0; i < 4 * ISimView.TicksPerSecond && !bit; i++) { loaded.Step(); bit = Bit(loaded, lb[truck].Id); Assert.False(float.IsInfinity(lb[truck].AimPitch)); }
        Assert.True(bit, "after the load the scoop never bit");
    }

    /// <summary>Under Hold a Plough stays put when bugs come near: no backing off, the arm stowed, and it says so. Break it once: let back-off run before the Hold.</summary>
    [Fact]
    public void HoldBeatsBackingOff()
    {
        var (s, _, group, truck) = WithPlough(); using var _s = s; var b = Field<Body[]>(s, "_b");
        for (var i = 0; i < 3 * ISimView.TicksPerSecond; i++) s.Step(); s.Give(new Order(OrderKind.Hold, group)); for (var i = 0; i < 2 * ISimView.TicksPerSecond; i++) s.Step();
        var at = new Vector2(b[truck].X, b[truck].Z); Place(s, "bug_burrow", at.X, at.Y - 50, 1); var g = new GroupInfo[512];
        for (var i = 0; i < 15 * ISimView.TicksPerSecond; i++) { s.Step(); var moved = Vector2.Distance(at, new(b[truck].X, b[truck].Z)); Assert.True(moved < 2, $"under Hold it moved {moved:0.0} m with bugs near"); }
        var doing = g[..s.CopyGroups(g)].First(x => x.Number == group).Doing; Assert.True(doing.StartsWith("Bugs near: holding"), $"it says \"{doing}\""); Assert.True(float.IsNaN(b[truck].AimPitch), "the arm is out");
    }
}
