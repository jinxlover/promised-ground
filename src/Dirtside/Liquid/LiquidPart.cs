using System.Numerics;
using Brutal.VulkanApi;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Liquid;

/// <summary>
/// Blood and bug juice in the picture (Build 5, item 1; U-liquids.md 3D and steps 7-10, check-U, Z5-critic C3). After each step of the rules it takes the rules' liquid
/// (<see cref="Earth.Liquid"/>) as our side sees it (<see cref="LiquidSeen"/>: only where watched now; elsewhere as last seen) and where blood ran into a river (the plume);
/// before each frame it chooses the blocks the card runs and draws (<see cref="LiquidGpu"/>). It decides nothing: the rules hold the volume, the card the detail.
/// </summary>
public sealed class LiquidPart : ILivePart, IOpaquePass
{
    public string Name => "liquid";
    public int Order => 115;

    private struct Plume { public float X, Z, Strength, Juice, DirX, DirZ; public double Seconds; }
    private readonly LiveContext _c; private readonly LiquidGpu? _gpu; private readonly Earth? _earth; private readonly LiquidSeen _seen;
    private readonly Action<CommandBuffer, FrameInfo> _record; private readonly Func<float, float, bool> _watchedPoint; private readonly Func<int, int, bool> _wetBlock, _watchedBlock;
    private readonly Plume[] _plumes = new Plume[LiquidGpu.MostPlumes]; private int _plumeN; private double _lastPlume = -1; private readonly LiquidPlume[] _newPlumes = new LiquidPlume[64];
    private Sim.Battle.BattleData.LiquidData _rules = new(); private IWar? _war; private int _steps = -1; private bool _ticked; private double _seconds;
    private double _frameMs; private int _frames;
    /// <summary>v0.3.11 (liquid): about how long a frame may take what changed from the rules' copy (ms). All of a big battle's tiles need two or three such frames, and the rules step five times a second.</summary>
    private const double TakeMs = 0.5;
    /// <summary>v0.3.11 (liquid): how far the camera goes from the middle of the card's window before the window follows (m): a tile or two come in at a time, never a wide strip.</summary>
    private const int FollowAfter = 32;

    public LiquidPart(LiveContext c)
    {
        _c = c; _gpu = c.Renderer.Ground?.Liquid; _earth = c.Renderer.Ground?.Earth; _seen = new(_gpu);
        _ = LiquidColours.From(c.Renderer.Look); // the colours come from planet.json only: a missing key stops here, by name
        _record = Record; _watchedPoint = (x, z) => _war!.WatchedAt(x, z); _wetBlock = (bx, bz) => _seen.Wet(bx, bz);
        _watchedBlock = (bx, bz) => _war is null || _war.WatchedAt((bx + 0.5f) * LiquidGpu.BlockMetres, (bz + 0.5f) * LiquidGpu.BlockMetres);
        if (_gpu is null) return;
        c.Renderer.BeforeGround.Add(_record); c.Renderer.Opaque.Add(this);
    }

    // ------------------------------------------------------------------ the rules' ticks

    public void OnTick(LiveContext c)
    {
        if (_gpu is null || _earth is null) return;
        _war = c.Sim as IWar; if (c.Sim is Sim.Battle.IChanging { Data: { } data }) _rules = data.Liquid; _ticked = true;
        foreach (ref readonly var h in c.Sim.Happenings) if (h.Kind == HappeningKind.Ground) _gpu.GroundChanged((float)h.X, (float)h.Z, h.Size * 2.2f + 1);
        var liquid = _earth.Liquid; _seconds = liquid.Seconds;
        if (liquid.Steps != _steps) { _steps = liquid.Steps; Plumes(liquid); } // the liquid itself is taken a few tiles a frame (Frame)
    }

    /// <summary>New plumes where blood or juice ran into water that our side watches; each leans out into the water from the bank.</summary>
    private void Plumes(Sim.Liquid liquid)
    {
        var n = liquid.CopyPlumes(_newPlumes); var since = _lastPlume; // every inflow of one step shares its time: take all of them, not only the first
        for (var k = 0; k < n; k++)
        {
            var p = _newPlumes[k]; if (p.Seconds <= since) continue; _lastPlume = Math.Max(_lastPlume, p.Seconds);
            if (_war is not null && !_war.WatchedAt(p.X, p.Z)) continue;
            _earth!.Land.Sample(p.X + 3, p.Z, out var e); _earth.Land.Sample(p.X - 3, p.Z, out var w); _earth.Land.Sample(p.X, p.Z + 3, out var nn); _earth.Land.Sample(p.X, p.Z - 3, out var s);
            var into = new Vector2(e.Water - w.Water, nn.Water - s.Water); into = into.LengthSquared() > 1e-8f ? Vector2.Normalize(into) : new Vector2(MathF.Cos(p.X), MathF.Sin(p.Z));
            // The same place again soon after: the plume there grows instead of a new one.
            var at = -1; for (var i = 0; i < _plumeN; i++) if (Vector2.DistanceSquared(new(_plumes[i].X, _plumes[i].Z), new(p.X, p.Z)) < 16 && p.Seconds - _plumes[i].Seconds < _rules.PlumeSeconds * 0.5) { at = i; break; }
            var strength = Math.Clamp(MathF.Log10(1 + p.Litres) / 2.5f, 0.15f, 1f);
            if (at >= 0) { ref var q = ref _plumes[at]; q.Strength = MathF.Min(1, MathF.Max(q.Strength, strength) + 0.05f); q.Juice = (q.Juice + p.Juice) * 0.5f; q.Seconds = p.Seconds; continue; }
            if (_plumeN == _plumes.Length) { var oldest = 0; for (var i = 1; i < _plumeN; i++) if (_plumes[i].Seconds < _plumes[oldest].Seconds) oldest = i; at = oldest; } else at = _plumeN++;
            _plumes[at] = new Plume { X = p.X, Z = p.Z, Strength = strength, Juice = p.Juice, DirX = into.X, DirZ = into.Y, Seconds = p.Seconds };
        }
    }

    // ------------------------------------------------------------------ frames

    public void Frame(LiveContext c)
    {
        if (_gpu is null) return; var began = System.Diagnostics.Stopwatch.GetTimestamp();
        // Liquid lies over every ground; the gore part puts itself last over it.
        var focus = new Vector2((float)(c.Camera.Focus.X + c.OriginX), (float)(c.Camera.Focus.Z + c.OriginZ));
        int wantX = ((int)MathF.Floor(focus.X) - LiquidGpu.CoarseSide / 2) & ~31, wantZ = ((int)MathF.Floor(focus.Y) - LiquidGpu.CoarseSide / 2) & ~31;
        if (Math.Abs((long)wantX - _gpu.CoarseX) > FollowAfter || Math.Abs((long)wantZ - _gpu.CoarseZ) > FollowAfter) _seen.Place(wantX, wantZ);
        if (_ticked) _seen.Look(_earth!.Liquid, _war is null ? null : _watchedPoint, MathF.Max(_rules.SoakHolds, 1), focus.X, focus.Y, TakeMs); // the rules stand still now (Picture.Ready)
        // Plumes that still show, into the card.
        var shown = 0; var plumes = _gpu.Plumes.Span;
        for (var i = 0; i < _plumeN && shown < LiquidGpu.MostPlumes; i++)
        {
            ref readonly var p = ref _plumes[i]; if (_seconds - p.Seconds > _rules.PlumeSeconds) continue;
            plumes[shown * 2] = new Vector4(p.X, p.Z, p.Strength, p.Juice); plumes[shown * 2 + 1] = new Vector4((float)p.Seconds, p.DirX, p.DirZ, 0); shown++;
        }
        _gpu.Plumes.Flush(0, shown * 2); _gpu.Rules(_rules, true, _seconds, shown);
        // The card's budget (U 5): two small steps a frame, one while the flow took more than a millisecond of the last frame.
        foreach (var (name, ms) in c.Renderer.LastTimings) if (name == "before the ground") _gpu.StepsAFrame = ms > 1.0 ? 1 : 2;
        var eye = c.Camera.Position(c.Aspect) + new Vector3((float)c.OriginX, 0, (float)c.OriginZ);
        _gpu.Frame(focus, eye, (float)(c.Time - c.PreviousTime), c.OriginX, c.OriginZ, (float)c.Time, _wetBlock, _watchedBlock);
        _frameMs += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds; _frames++;
    }

    private void Record(CommandBuffer commands, FrameInfo info) => _gpu?.RecordFlow(commands, info);

    public void Prepare(in FrameInfo frame) { }
    public void Draw(CommandBuffer commands, in FrameInfo frame) => _gpu?.DrawSurface(commands, frame);

    public string? Summary => _gpu is null ? null : FormattableString.Invariant($"{_seen.Kept} tiles seen, {_seen.Sent} sent, {_gpu.Running} blocks flowing, {_gpu.Held} held as last seen, {_gpu.Drawn} drawn, {_gpu.GroundFilled} blocks of ground taken, {_plumeN} plumes, {_frameMs / Math.Max(1, _frames):F2} ms a frame, taking at most {_seen.Most:F2}");

    public void Dispose()
    {
        if (_gpu is null) return;
        _c.Renderer.BeforeGround.Remove(_record); _c.Renderer.Opaque.Remove(this);
    }
}
