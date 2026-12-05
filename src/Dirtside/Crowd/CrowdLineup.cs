using Dirtside.Sim;

namespace Dirtside.Crowd;

/// <summary>--live lineup: our soldiers stood up to be looked at, facing west. In front each kind at rest, one turned round, then the rifleman's acts;
/// behind them forty in ranks, as a battle shows them. DIRTSIDE_PAINT=all dresses every one in another scheme.</summary>
public sealed class CrowdLineup : ISim
{
    private readonly BodyView[] _b; private readonly Func<double, double, float> _ground;

    public CrowdLineup(Func<double, double, float> ground)
    {
        _ground = ground; string[] names = ["soldier_rifle", "soldier_gunner", "soldier_sergeant", "soldier_flame"]; Kinds = [.. names.Select(n => new KindInfo(n, Side.Humans, false, 0.4f, 1.85f, ["standard"], []))]; var list = new List<BodyView>();
        void Put(int kind, Act act, double x, double z, float yaw = -MathF.PI / 2 + 0.3f) => list.Add(new BodyView { Id = list.Count, Kind = (ushort)kind, Side = Side.Humans, Act = act, X = x, Z = z, Yaw = yaw, AimYaw = yaw, Health = act == Act.Dead ? 0 : 1, Carrier = -1 });
        Put(0, Act.Idle, 0, -3.5); Put(0, Act.Idle, 0, -2.1, MathF.PI / 2); Put(1, Act.Idle, 0, -0.7); Put(2, Act.Idle, 0, 0.7); Put(3, Act.Idle, 0, 2.1); Put(0, Act.Aim, 0, 3.5); Put(1, Act.Fire, 0, 5.2); Put(0, Act.TakeCover, 0, 6.6); Put(0, Act.Dead, 0, 8.6); Put(1, Act.Reload, 0, 10.4);
        for (var i = 0; i < 40; i++) Put(i % 8 == 3 ? 1 : i % 10 == 0 ? 2 : i % 16 == 5 ? 3 : 0, i % 3 == 0 ? Act.Aim : Act.Idle, 9 + i / 10 * 2.2, (i % 10 - 4.5) * 1.6 + i / 10 % 2 * 0.8, -MathF.PI / 2 + 0.2f * MathF.Sin(i * 2.1f));
        _b = [.. list];
    }

    public long Tick { get; private set; }
    public IReadOnlyList<KindInfo> Kinds { get; }
    public IReadOnlyList<string> Items { get; } = ["nothing"];
    public ReadOnlySpan<BodyView> Bodies => _b;
    public ReadOnlySpan<PlaceView> Places => [];
    public ReadOnlySpan<Happening> Happenings => [];
    public float Ground(double x, double z) => _ground(x, z);
    public double HalfSize => 300;
    public ulong Seed => 0;
    public void Step() { Tick++; for (var i = 0; i < _b.Length; i++) { ref var b = ref _b[i]; b.ActTime += 1f / ISimView.TicksPerSecond; if (b.Act == Act.Fire && b.ActTime > 0.4f) b.ActTime = 0; } }
}
