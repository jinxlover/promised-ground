using System.Numerics;
using System.Runtime.InteropServices;

namespace Dirtside.Sim.Factory;

/// <summary>
/// What every set of rules shares: time, bodies, places, happenings, dice and the ground. The factory rules and the battle rules
/// hang on one of these; neither owns it. A body has one <see cref="Hand"/> at a time: the rules that move it. To borrow a soldier
/// or a fighter, take it with <see cref="Claim"/>, move it as you like, and give it back with <see cref="Release"/>; the factory
/// then walks it home. If it dies, call <see cref="Kill"/>: the factory buries or melts what is left.
/// </summary>
public sealed class World(ulong seed, double halfSize, Func<double, double, float>? ground = null)
{
    public const int Second = ISimView.TicksPerSecond; public const float Dt = 1f / Second;
    /// <summary>For loading a saved war's yards: what was saved is filled in after.</summary>
    private World() : this(0, 0) { }
    [Save.Made("given again by whoever builds the world; a war yard's world has none")] private readonly Func<double, double, float>? _ground = ground; private readonly List<Happening> _happenings = new(256);
    public ulong Seed { get; } = seed;
    public double HalfSize { get; } = halfSize;
    public long Tick { get; private set; }
    public double Time => Tick * (double)Dt;
    public Bodies Bodies { get; } = new();
    public Places Places { get; } = new();
    public ReadOnlySpan<Happening> Happenings => CollectionsMarshal.AsSpan(_happenings);
    public float Ground(double x, double z) => _ground?.Invoke(x, z) ?? 0;
    /// <summary>Each system's own stream of chance, so that one more throw in one never changes another.</summary>
    public Dice DiceFor(string system) { var h = Seed; foreach (var c in system) h = Dice.Mix(h ^ c); return new Dice(h); }
    /// <summary>Told wherever something is built or worn, so the land can drop the trees there.</summary>
    [Save.Made("given again by whoever builds the world; a war yard's world has none")] public Action<double, double, float>? Clears { get; set; }
    public void Begin() { Tick++; _happenings.Clear(); }
    public void Say(in Happening h) => _happenings.Add(h);
    public void Say(HappeningKind kind, double x, double z, int body = -1, int other = -1, int what = 0, float size = 1) =>
        _happenings.Add(new Happening(kind, 0, body, other, (ushort)what, x, z, 0, Vector3.Zero, size));

    /// <summary>Who moves each body.</summary>
    public enum Hand : byte { Factory, Battle }
    public void Claim(int body) => Bodies.HandOf(body) = Hand.Battle;
    public void Release(int body) => Bodies.HandOf(body) = Hand.Factory;
    /// <summary>Marks it dead where it lies. The factory rules notice at their next step.</summary>
    public void Kill(int body, Vector3 push = default, float torn = 0)
    {
        ref var b = ref Bodies.Of(body); if (b.Act == Act.Dead) return;
        b.Act = Act.Dead; b.ActTime = 0; b.Health = 0; b.Velocity = default; _happenings.Add(new Happening(HappeningKind.Death, 0, body, -1, 0, b.X, b.Z, 0, push, torn));
    }
}

/// <summary>The living and the dead, packed together; a body keeps its number for ever but not its spot in the list.</summary>
public sealed class Bodies
{
    private BodyView[] _b = new BodyView[2048]; private int[] _at = new int[4096]; private World.Hand[] _hand = new World.Hand[4096]; private int _next;
    public int Count { get; private set; }
    public ReadOnlySpan<BodyView> View => _b.AsSpan(0, Count);
    public int Add(ushort kind, Side side, double x, double z, byte look = 0)
    {
        if (Count == _b.Length) Array.Resize(ref _b, Count * 2);
        if (_next == _at.Length) { Array.Resize(ref _at, _next * 2); Array.Resize(ref _hand, _next * 2); }
        _b[Count] = new BodyView { Id = _next, Kind = kind, Side = side, X = x, Z = z, Look = look, Health = 1, Carrier = -1 }; _at[_next] = Count++; return _next++;
    }
    public bool Here(int id) => id >= 0 && id < _next && _at[id] >= 0;
    /// <summary>Don't hold this across an <see cref="Add"/> or <see cref="Remove"/>.</summary>
    public ref BodyView Of(int id) => ref _b[_at[id]];
    public ref World.Hand HandOf(int id) => ref _hand[id];
    public void Remove(int id) { var i = _at[id]; if (i < 0) return; _at[id] = -1; if (i != --Count) { _b[i] = _b[Count]; _at[_b[i].Id] = i; } }
}

/// <summary>Things that stand still, kept the same way.</summary>
public sealed class Places
{
    private PlaceView[] _p = new PlaceView[4096]; private int[] _at = new int[4096]; private int _next;
    public int Count { get; private set; }
    public ReadOnlySpan<PlaceView> View => _p.AsSpan(0, Count);
    public int Add(ushort kind, Side side, double x, double z, float yaw, float built = 1)
    {
        if (Count == _p.Length) Array.Resize(ref _p, Count * 2);
        if (_next == _at.Length) Array.Resize(ref _at, _next * 2);
        _p[Count] = new PlaceView { Id = _next, Kind = kind, Side = side, X = x, Z = z, Yaw = yaw, Built = built, Health = 1, Version = 1 }; _at[_next] = Count++; return _next++;
    }
    public bool Here(int id) => id >= 0 && id < _next && _at[id] >= 0;
    public ref PlaceView Of(int id) => ref _p[_at[id]];
    public void Remove(int id) { var i = _at[id]; if (i < 0) return; _at[id] = -1; if (i != --Count) { _p[i] = _p[Count]; _at[_p[i].Id] = i; } }
}
