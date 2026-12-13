using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Assets;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Ground;

/// <summary>
/// v0.3.10 (v0310-bugs-seen, issue 112): a Rocket bug's dart lies where it came down, split and hollow on the wet white salt it spilt (round_dart_spent.glb: the salt is part of the model). A fixed ring of
/// look.rounds.dartsSpent: the oldest gives way. One that went into an aircraft or a roof leaves nothing. Picture only, so not in a save: after a load the ground is clean.
/// </summary>
public sealed class SpentDarts : ILivePart
{
    private const ushort DartBurst = 29; // the Blast's What (the rules' SnufferDart)
    private struct Lying { public double X, Z; public float Yaw; }

    private readonly Model _model; private readonly Lying[] _lie; private readonly List<Matrix4x4> _at; private int _next, _n; private bool _moved; private double _ox, _oz, _drawn; private long _last = -1; private Dice _d;

    public string Name => "spent darts";
    public int Order => 11;
    public string? Summary => _n > 0 ? $"{_n} spent darts lie about" : null;

    public SpentDarts(LiveContext c)
    {
        _d = new Dice(c.Sim.Seed ^ 0xDA27); var most = Math.Clamp((c.Sim as IChanging)?.Data.Look.Rounds?.DartsSpent ?? 64, 0, 512); _lie = new Lying[most]; _at = new List<Matrix4x4>(most); _model = GlbLoader.Load(System.IO.Path.Combine(AssetFolder.Find(), "models", "round_dart_spent.glb"));
        if (most > 0) c.Meshes.Ready(_model); // v0.3.11 (card): its textures at the loading, not when the first dart lands
    }

    public void OnTick(LiveContext c)
    {
        if (c.Sim.Tick < _last) { _n = _next = 0; _moved = true; } _last = c.Sim.Tick; if (_lie.Length == 0) return; var war = c.Sim as IWar; // an older save loaded into the same picture
        foreach (ref readonly var h in c.Sim.Happenings)
        {
            if (h.Kind != HappeningKind.Blast || h.What != DartBurst || h.Body < 0 || h.Lift > 1 || war is not null && war.Hides(h)) continue;
            _lie[_next] = new Lying { X = h.X, Z = h.Z, Yaw = _d.Range(0, MathF.Tau) }; _next = (_next + 1) % _lie.Length; _n = Math.Min(_n + 1, _lie.Length); _moved = true;
        }
    }

    public void Frame(LiveContext c)
    {
        // Put again as one falls, as the picture moves, and every few seconds for the ground shelled under them.
        if (!_moved && (_n == 0 || _ox == c.OriginX && _oz == c.OriginZ && Math.Abs(c.TickTime - _drawn) < 5)) return; _moved = false; _ox = c.OriginX; _oz = c.OriginZ; _drawn = c.TickTime; _at.Clear();
        for (var i = 0; i < _n; i++)
        {
            ref readonly var l = ref _lie[i]; float y = c.Sim.Ground(l.X, l.Z), ex = c.Sim.Ground(l.X + 0.8, l.Z) - y, ez = c.Sim.Ground(l.X, l.Z + 0.8) - y; var up = Vector3.Normalize(new Vector3(-ex, 0.8f, -ez)); var right = Vector3.Normalize(Vector3.Cross(up, Vector3.UnitZ)); var ahead = Vector3.Cross(right, up);
            _at.Add(Matrix4x4.CreateRotationY(l.Yaw) * new Matrix4x4(right.X, right.Y, right.Z, 0, up.X, up.Y, up.Z, 0, ahead.X, ahead.Y, ahead.Z, 0, 0, 0, 0, 1) * Matrix4x4.CreateTranslation((float)(l.X - c.OriginX), y - 0.02f + StripGround.Over(l.X, l.Z) /* on a strip it lies on the planks */, (float)(l.Z - c.OriginZ)));
        }
        c.Meshes.Draw(_model, CollectionsMarshal.AsSpan(_at), castsShadow: false); // it lies flat: a new one needn't redraw the kept shadows
    }

    public void Dispose() { }
}
