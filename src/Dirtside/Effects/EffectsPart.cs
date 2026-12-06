using System.Numerics;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Effects;

/// <summary>
/// Explosions, gunfire, hits, fires and smoke, live from <see cref="ISimView.Happenings"/>. Blasts are marched volumes
/// (<see cref="LiveVolumes"/>) with earth, sparks and dust over them (<see cref="FxParticles"/>); everything else is particles and lights.
/// Nothing is allocated per event. What it reads:
/// <list type="bullet">
/// <item>Blast: Size = kg of explosive, Lift over 1.5 m = in the air, From = the way the shell flew (or up, or nothing).</item>
/// <item>Shot: From = direction, Size = calibre in mm, Other = the body shot at (where a tracer ends). Hit: the body's look says iron or not.</item>
/// <item>Fire: Size = metres across (0 = 2.6), What = seconds it lasts (0 = 25). Smoke: the same (0 = 6 m, 20 s), white;
/// black with a Lift below 0 (its height is then -Lift). Told again with the same Body, or at the same spot, it goes on.</item>
/// </list>
/// Heave (Build 4): dust jumping off ground that heaves over a tunnel; From up: the bug hole breaks open. Spray, PartOff and Death are the gore's; Ground is the ground's.
/// </summary>
public sealed class EffectsPart : ILivePart, IFrameLights
{
    private const int MaxFlashes = 256, FlashLights = 5;
    /// <summary>The wind over the whole field (m/s). W2: from the weather.</summary>
    public static readonly Vector3 Wind = new(1.5f, 0, 0.75f);
    private static readonly Vector3 Earth = new(0.115f, 0.083f, 0.056f);
    /// <summary>Freshly dug earth: pale clay (ART.md: "holes, stumps, pale clay").</summary>
    private static readonly Vector3 Clay = new(0.30f, 0.24f, 0.17f);

    private struct Flash { public double At; public Vector3 Place; public float Size; }

    private readonly VolumePass _pass;
    private readonly LiveVolumes _volumes;
    private readonly FxParticles _particles;
    private readonly Flash[] _flashes = new Flash[MaxFlashes];
    private readonly Func<float, float, float> _ground;
    private readonly LiveContext _c;
    private int _nextFlash, _blasts, _shots, _hits;
    private int[] _where = new int[16384];
    private bool _mapped;
    private double _originX, _originZ;
    private Dice _d;

    public static EffectsPart? Current { get; private set; }
    public int VolumesNow => _volumes.Used;
    /// <summary>For the log: clouds that gave way to newer ones, frames whose particles were full, particles now.</summary>
    public (int Volumes, int Frames, int Particles) Given => (_volumes.Dropped, _particles.Skipped, _particles.LastBlocks * 64);
    public string Name => "effects";
    public int Order => 200;

    public EffectsPart(LiveContext c)
    {
        _c = c; _d = new Dice(c.Sim.Seed ^ 0xEFFEC7UL); (_originX, _originZ) = (c.OriginX, c.OriginZ); _ground = (x, z) => c.Sim.Ground(x + c.OriginX, z + c.OriginZ);
        _pass = new VolumePass(c.Gpu, c.Renderer.Lighting, c.Renderer.Scene, LiveVolumes.Load(c.Quality.SmallVolumes), c.Quality.VolumeDivisor, c.Working);
        try
        {
            _volumes = new LiveVolumes(_pass) { Wind = Wind }; _pass.Feed = _volumes;
            _particles = new FxParticles(c.Gpu, c.Renderer.Lighting, c.Renderer.Scene, _pass) { Wind = Wind };
        }
        catch { _pass.Dispose(); throw; }
        Current = this; c.Renderer.Volumes = _pass; c.Renderer.Lights.Add(this); ParticleChain.Add(c.Renderer, _particles);
    }

    public void OnTick(LiveContext c)
    {
        Follow(c); _mapped = false; _volumes.Now = c.TickTime; var all = c.Sim.Happenings; var bodies = c.Sim.Bodies; var hitsLeft = 120;
        for (var n = 0; n < all.Length; n++)
        {
            ref readonly var h = ref all[n]; var at = c.TickTime + h.At / ISimView.TicksPerSecond;
            switch (h.Kind)
            {
                case HappeningKind.Blast: Blast(c, h, at); break;
                case HappeningKind.Shot: Shot(c, h, at, n + 1 < all.Length && all[n + 1].Kind == HappeningKind.Hit && all[n + 1].Body == h.Other, bodies); break;
                case HappeningKind.Hit when hitsLeft-- > 0: Hit(c, h, at, bodies); break;
                case HappeningKind.Fire:
                {
                    var size = h.Size > 0 ? h.Size : 2.6f; var seconds = h.What > 0 ? h.What : 25; var place = c.Place(h.X, h.Z, h.Lift);
                    _particles.Fire(place, size * 0.5f, seconds, !_volumes.Fire(place, size, seconds, at, h.Body, ref _d), at, h.Body, ref _d); break;
                }
                case HappeningKind.Smoke:
                {
                    var black = h.Lift < 0; _volumes.Smoke(c.Place(h.X, h.Z, MathF.Abs(h.Lift)), h.Size > 0 ? h.Size : 6, h.What > 0 ? h.What : 20, black, at, h.Body, ref _d); break;
                }
                case HappeningKind.Gas: // Size = radius: a low pale haze, no neon (DOCTRINE 3d)
                    _volumes.Gas(c.Place(h.X, h.Z, h.Lift), h.Size > 0 ? h.Size * 2 : 9, h.What > 0 ? h.What : 30, at, h.Body, ref _d); break;
                case HappeningKind.Heave: Heave(c, h, at); break; // Build 4 (tunnels): the ground heaves over a tunnel, then breaks open
            }
        }
        Digging(c);
    }

    /// <summary>Build 4 (workers-dig, item 12): earth flies off a shovel. The crowd tells each stroke whose clip passed the throw or the drive this tick (CrowdPart.Strokes, near the camera
    /// only); a few puffs of pale clay go off the blade, to the digger's left and up at the throw, a small one at the drive (assets/anim/work.json).</summary>
    private void Digging(LiveContext c)
    {
        if (Crowd.CrowdPart.Current is not { } crowd) return; var w = crowd.Work;
        foreach (ref readonly var k in crowd.Strokes)
        {
            var place = c.Place(k.X, k.Z, MathF.Max(0.05f, k.Lift)); var n = k.Throw ? w.Puffs : w.DrivePuffs;
            for (var i = 0; i < n; i++) _particles.Small(2, place + new Vector3(_d.Range(-0.12f, 0.12f), 0, _d.Range(-0.12f, 0.12f)), Vector3.Normalize(k.Dir + new Vector3(_d.Range(-0.25f, 0.25f), _d.Range(0, 0.3f), _d.Range(-0.25f, 0.25f))),
                w.PuffSize * (k.Throw ? _d.Range(0.8f, 1.2f) : 0.6f), w.PuffLife, 0, Clay * _d.Range(0.85f, 1.15f), c.TickTime + i * 0.02, ref _d);
        }
    }

    private void Blast(LiveContext c, in Happening h, double at)
    {
        _blasts++; var k = LiveVolumes.SizeOf(h.Size); var place = c.Place(h.X, h.Z, h.Lift); var way = h.From.LengthSquared() > 0.01f ? Vector3.Normalize(h.From) : Vector3.UnitY;
        var puffs = !_volumes.Blast(place, h.Size, h.From, h.Lift, at, ref _d, Earth); var lean = new Vector3(way.X, 0, way.Z) * 0.8f + new Vector3(_d.Range(-0.25f, 0.25f), 0, _d.Range(-0.25f, 0.25f));
        _particles.Blast(place, k * 1.12f, lean, Earth * _d.Range(0.8f, 1.2f), at, ref _d, puffs, _ground);
    }

    /// <summary>Build 4 (tunnels track): once a second while the ground heaves over a bug hole, dust and clods jump from the rising ground (Size = the hole's radius); when it
    /// breaks open (From up) earth bursts out of it and a cloud of dust hangs over it. Only where somebody of ours watches.</summary>
    private void Heave(LiveContext c, in Happening h, double at)
    {
        if (c.Sim is IWar war && !war.WatchedAt((float)h.X, (float)h.Z)) return; var r = MathF.Max(0.5f, h.Size); var opening = h.From.Y > 0.5f;
        if (opening) { _particles.Blast(c.Place(h.X, h.Z), MathF.Min(1, r / 7), Vector3.UnitY * 0.3f, Earth * _d.Range(0.9f, 1.15f), at, ref _d, true, _ground); _volumes.Smoke(c.Place(h.X, h.Z, 0.5f), r * 2.2f, 12, false, at, -1, ref _d); return; }
        for (var i = 0; i < 6; i++) { var a = _d.Range(0, MathF.Tau); var o = r * MathF.Sqrt(_d.Unit()) * 1.3f; _particles.Small(2, c.Place(h.X + MathF.Sin(a) * o, h.Z + MathF.Cos(a) * o), Vector3.UnitY, 0.8f + 0.25f * r, 1.2f, 0, Earth * _d.Range(0.85f, 1.2f), at + _d.Range(0, 0.9f), ref _d); }
    }

    private void Shot(LiveContext c, in Happening h, double at, bool struck, ReadOnlySpan<BodyView> bodies)
    {
        _shots++; if (h.From.LengthSquared() < 1e-4f) return;
        var way = Vector3.Normalize(h.From); var size = Math.Clamp(h.Size / 12f, 0.35f, 5f); var muzzle = c.Place(h.X, h.Z, h.Lift) + way * (0.6f + 0.25f * size); var far = 90f; var target = h.Other >= 0 ? Find(h.Other, bodies) : -1;
        if (target >= 0)
        {
            ref readonly var b = ref bodies[target]; var to = c.Place(b.X, b.Z, b.Lift + c.Sim.Kinds[b.Kind].Height * 0.5f) - muzzle; far = to.Length();
            if (far > 1) way = Vector3.Normalize(to / far + new Vector3(_d.Range(-1, 1), _d.Range(-0.6f, 0.6f), _d.Range(-1, 1)) * (struck ? 0.002f : 0.012f));
        }
        var tracer = h.Size >= 10 ? _d.Chance(0.4f) : _d.Chance(0.16f);
        if (!struck)
        {
            // It flies on until the ground is in the way.
            var p = muzzle + way * far; var gone = far; while (gone < 220 && p.Y > _ground(p.X, p.Z)) { gone += 2.5f; p += way * 2.5f; }
            if (gone < 220) { p.Y = _ground(p.X, p.Z); _particles.Small(2, p, way, 0.5f + 0.5f * size, 1.3f, 0, Earth, at + gone / 620.0, ref _d); }
            far = gone;
        }
        _particles.Small(tracer ? 1 : 0, muzzle, way, size, 1.1f + 0.35f * size, far, Vector3.One, at, ref _d);
        _flashes[_nextFlash] = new Flash { At = at, Place = muzzle + way * 0.4f, Size = size }; _nextFlash = (_nextFlash + 1) % MaxFlashes;
    }

    private void Hit(LiveContext c, in Happening h, double at, ReadOnlySpan<BodyView> bodies)
    {
        var i = Find(h.Body, bodies); if (i < 0 || bodies[i].Side == Side.Humans) return;
        _hits++; ref readonly var b = ref bodies[i]; var kind = c.Sim.Kinds[b.Kind]; var look = b.Look < kind.Looks.Count ? kind.Looks[b.Look] : "";
        var metal = look is "iron" or "copper" or "heavy"; var way = h.From.LengthSquared() > 1e-4f ? Vector3.Normalize(h.From) : -Vector3.UnitY;
        _particles.Small(metal ? 3 : 4, c.Place(h.X, h.Z, h.Lift) - way * kind.Radius * 0.7f, way, 0.7f + 0.5f * h.Size, 0.75f, 0, metal ? new Vector3(0.2f, 0.19f, 0.18f) : new Vector3(0.25f, 0.21f, 0.16f), at, ref _d);
    }

    /// <summary>Where body <paramref name="id"/> is in the list (a table made once a tick, only if anything asks).</summary>
    private int Find(int id, ReadOnlySpan<BodyView> bodies)
    {
        if (!_mapped)
        {
            _mapped = true; if (_where.Length < bodies.Length * 2) _where = new int[(int)BitOperations.RoundUpToPowerOf2((uint)bodies.Length * 2)];
            Array.Clear(_where); for (var i = 0; i < bodies.Length; i++) { var s = Place(bodies[i].Id); while (_where[s] != 0) s = (s + 1) & (_where.Length - 1); _where[s] = i + 1; }
        }
        for (var s = Place(id); _where[s] != 0; s = (s + 1) & (_where.Length - 1)) if (bodies[_where[s] - 1].Id == id) return _where[s] - 1;
        return -1;
    }
    private int Place(int id) => (int)((uint)id * 2654435761u >> 8) & (_where.Length - 1);

    private void Follow(LiveContext c)
    {
        if (c.OriginX == _originX && c.OriginZ == _originZ) return;
        var by = new Vector3((float)(_originX - c.OriginX), 0, (float)(_originZ - c.OriginZ)); (_originX, _originZ) = (c.OriginX, c.OriginZ); _volumes.Shift(by); _particles.Shift(by);
        for (var i = 0; i < MaxFlashes; i++) _flashes[i].Place += by;
    }

    public void Frame(LiveContext c) { Follow(c); _volumes.Now = _particles.Now = c.Time; }

    /// <summary>Muzzle light for the few best-seen guns; explosions and fires come after and take the rest.</summary>
    public void AddLights(float time, ref FrameConstants constants)
    {
        var now = _c.Time; Span<int> best = stackalloc int[FlashLights]; Span<float> worth = stackalloc float[FlashLights]; worth.Clear();
        for (var i = 0; i < MaxFlashes; i++)
        {
            ref var f = ref _flashes[i]; var t = now - f.At; if (f.Size <= 0 || t < 0 || t > 0.07) continue;
            var w = f.Size * (float)(1 - t / 0.07) / MathF.Max(Vector3.DistanceSquared(f.Place, _c.Camera.Focus), 25f);
            for (var s = 0; s < FlashLights; s++) if (w > worth[s]) { for (var m = FlashLights - 1; m > s; m--) (worth[m], best[m]) = (worth[m - 1], best[m - 1]); (worth[s], best[s]) = (w, i); break; }
        }
        for (var s = 0; s < FlashLights && worth[s] > 0; s++)
        {
            var slot = (int)constants.Jitter.W; if (slot >= FrameLighting.MaxPointLights) return;
            ref var f = ref _flashes[best[s]]; var power = 30f * f.Size * (float)(1 - (now - f.At) / 0.07);
            constants.PointLights[slot * 2] = new Vector4(f.Place, 5f + 3.5f * f.Size); constants.PointLights[slot * 2 + 1] = new Vector4(new Vector3(1f, 0.62f, 0.32f) * power, 0); constants.Jitter.W = slot + 1;
        }
    }

    public string? Summary => $"{_blasts} blasts, {_shots} shots, {_hits} hits; {_volumes.Used} volumes now, {_volumes.Most} at most, {_volumes.Dropped} gave way; {_particles.LastBlocks * 64} particles now, {_particles.MostBlocks * 64} at most"
        + $"{(_particles.Skipped > 0 ? $" ({_particles.Skipped} frames full)" : "")}; march 1/{_pass.Divisor}; {_pass.Bytes >> 20} MB of volumes";

    public void Dispose() { _particles.Dispose(); _pass.Dispose(); }
}
