using System.Numerics;
using System.Text.Json;
using Dirtside.Assets;
using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>
/// --live yard: not a battle but a parade ground, to look at bodies. One lane per kind (the stand-in's, and every kind with a
/// <c>.body.json</c> in assets/models): each act, each shell, each part gone, dead, with a load, walking a circle. Then a giant with riders.
/// </summary>
public sealed class CrowdYard : ISim
{
    private readonly List<BodyView> _list = []; private readonly BodyView[] _b; private readonly List<(double X, double Z, float Radius, float Speed, float Phase)> _walk = []; private readonly Func<double, double, float> _ground;

    public CrowdYard(Func<double, double, float> ground)
    {
        _ground = ground; var kinds = new StandIn(1, 1, 1, ground).Kinds.ToList(); var folder = Path.Combine(AssetFolder.Find(), "models");
        foreach (var file in Directory.GetFiles(folder, "*.body.json").Order())
        {
            var name = Path.GetFileName(file)[..^".body.json".Length]; if (kinds.Any(k => k.Name == name)) continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(file)); var r = doc.RootElement; string[] Names(string p) => !r.TryGetProperty(p, out var e) ? [] : e.ValueKind == JsonValueKind.Array ? [.. e.EnumerateArray().Select(x => x.GetProperty("name"u8).GetString()!)] : [.. e.EnumerateObject().Select(x => x.Name)];
            kinds.Add(new KindInfo(name, name.StartsWith("bug") ? Side.Bugs : Side.Humans, false, r.GetProperty("radius"u8).GetSingle(), r.GetProperty("height"u8).GetSingle(), Names("looks"), Names("parts")));
        }
        Kinds = kinds; double z = -30; var bier = -1;
        for (var k = 0; k < kinds.Count; k++)
        {
            var info = kinds[k]; var step = Math.Max(1.5, info.Radius * 2.4); var x = -55.0; z += step * 0.5 + 2; void Put(Act act, int look = 0, int lost = 0, Cargo load = default, float lift = 0, float health = 1, float walk = 0)
            {
                if (walk > 0) x += step * 1.4; _list.Add(new BodyView { Id = _list.Count, Kind = (ushort)k, Side = info.Side, Act = act, X = x, Z = z, Yaw = 0.5f, AimYaw = 0.5f, Health = health, Look = (byte)look, PartsLost = (ushort)lost, Load = load, Lift = lift, Carrier = -1 }); _walk.Add((x, z, walk > 0 ? info.Radius * 2.2f : 0, walk, k)); x += walk > 0 ? step * 2.4 : step;
            }
            if (info.Height > 3 && bier < 0) bier = _list.Count + 1;
            foreach (var act in info.Side == Side.Bugs ? [Act.Idle, Act.Walk, Act.Strike, Act.Feed] : new[] { Act.Idle, Act.Aim, Act.Fire, Act.Throw, Act.Crawl, Act.Wounded, Act.Walk }) Put(act, walk: act == Act.Walk ? 1.2f : 0);
            Put(Act.Run, walk: info.Radius < 1 ? 4.5f : 2.2f); for (var i = 0; i < 3; i++) Put(Act.Dead, 0, i == 2 ? 0b100110 : 0, health: 0);
            for (var l = 1; l < info.Looks.Count; l++) Put(Act.Idle, l);
            if (info.Parts.Count > 0) { Put(Act.Idle, 0, 0b000000000101, health: 0.5f); Put(Act.Idle, 0, 0b000010110000, health: 0.4f); Put(Act.Idle, 0, 0b111111000000, health: 0.2f); Put(Act.Idle, 0, 0xFFF, health: 0.1f); }
            for (var i = 1; i < Items.Count; i += 2) Put(Act.Carry, 0, 0, new Cargo((ushort)i, (ushort)(i * 2)), walk: i == 1 ? 1 : 0);
            Put(Act.Emerge); z += step * 0.5 + 2;
        }
        if (bier >= 0) for (var i = 0; i < 10; i++) { _list.Add(new BodyView { Id = _list.Count, Kind = StandIn.Hurrier, Side = Side.Bugs, Act = Act.Ride, X = _list[bier].X, Z = _list[bier].Z, Health = 1, Carrier = bier, Look = (byte)(i % 3) }); _walk.Add((0, 0, 0, 0, 0)); }
        _b = [.. _list];
    }

    public long Tick { get; private set; }
    public IReadOnlyList<KindInfo> Kinds { get; }
    public IReadOnlyList<string> Items { get; } = ["nothing", "iron_ore", "copper_ore", "coal", "stone", "crude", "slag", "meat"];
    public ReadOnlySpan<BodyView> Bodies => _b;
    public ReadOnlySpan<PlaceView> Places => [];
    public ReadOnlySpan<Happening> Happenings => [];
    public float Ground(double x, double z) => _ground(x, z);
    public double HalfSize => 300;
    public ulong Seed => 0;

    public void Step()
    {
        const float dt = 1f / ISimView.TicksPerSecond; Tick++;
        for (var i = 0; i < _b.Length; i++)
        {
            ref var b = ref _b[i]; b.ActTime += dt; if (b.Act is Act.Emerge or Act.Throw && b.ActTime > 4) b.ActTime = 0; if (b.Act == Act.Dead && b.ActTime > 5) { b.ActTime = 5; }
            var (x, z, r, speed, phase) = _walk[i]; if (r <= 0) continue;
            var a = phase + Tick * dt * speed / r; b.X = x + MathF.Cos(a) * r; b.Z = z + MathF.Sin(a) * r; b.Velocity = new Vector2(-MathF.Sin(a), MathF.Cos(a)) * speed; b.Yaw = MathF.Atan2(b.Velocity.X, b.Velocity.Y);
        }
        // The list is turned round now and then, so matching bodies by Id is always being tried.
        if (Tick % 7 == 0) Swap();
    }

    private void Swap() { var i = (int)(Tick / 7 % (_b.Length - 1)); (_b[i], _b[i + 1]) = (_b[i + 1], _b[i]); (_walk[i], _walk[i + 1]) = (_walk[i + 1], _walk[i]); }
}
