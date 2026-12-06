using System.Numerics;
using Dirtside.Effects;
using Dirtside.Live;
using Dirtside.Sim;

namespace Dirtside.Ground;

/// <summary>
/// Build 5 (item 32, look-wire W4): what drifts over the planet near the camera. Pale spores over living ground, dull deep-red embers over burnt ground and glowing cracks,
/// and a dark smoke column over the nearest volcanic vents (the middles of the districts, from the seed). How many: planet.json look "ground" (spores, embers, moteReach,
/// vents; 0 today); colours: look "spores", "glowCrack", "char". Only near the camera, none in the wide view; battle effects share the same particles and always win.
/// The picture only; nothing is made per frame.
/// </summary>
public sealed class GroundMotes : ILivePart
{
    /// <summary>Wider than this (metres across the view) nothing drifts: from up there motes are not seen.</summary>
    private const float WideView = 600;
    private const float SporeLife = 9, EmberLife = 6, VentLife = 12, VentEvery = 1.6f;
    private readonly Earth? _earth; private Dice _d; private double _last = double.NaN; private float _spores, _embers, _vents;

    public string Name => "motes";
    public int Order => 210;

    public GroundMotes(LiveContext c) { _earth = (c.Sim as IEarthed)?.Earth; _d = new Dice(c.Sim.Seed ^ 0x5B0E5UL); }

    public void OnTick(LiveContext c) { }

    public void Frame(LiveContext c)
    {
        if (_earth is null || FxParticles.Current is not { } fx) return; var now = c.Time; var dt = double.IsNaN(_last) ? 0 : Math.Clamp(now - _last, 0, 0.25); _last = now;
        var look = c.Renderer.Look; var g = GroundNumbers.Of(look); if (g.Spores + g.Embers + g.Vents == 0 || c.Camera.ViewWidthMetres > WideView) return;
        var focus = c.Camera.HasEye ? c.Camera.Position(1) : c.Camera.Focus; var reach = MathF.Max(10, g.MoteReach);
        // Clusters of eight: as many alive as the look asks for, each living its few seconds.
        _spores += (float)dt * g.Spores / 8f / SporeLife; _embers += (float)dt * g.Embers / 8f / EmberLife;
        for (var tries = 0; tries < 8 && (_spores >= 1 || _embers >= 1); tries++)
        {
            float px = focus.X + _d.Range(-reach, reach), pz = focus.Z + _d.Range(-reach, reach); double x = px + c.OriginX, z = pz + c.OriginZ;
            var soil = _earth.Soil(x, z); var h = _earth.Land.Sample(x, z, out var kind); if (kind.Water > 0.45f) continue; var alive = Living.At((float)x, (float)z, h, kind, g.Alive);
            var glow = (LandMap.Current?.GlowAt(x, z) ?? 0) * (1 - alive);
            if (_embers >= 1 && (soil.Z > 0.45f || glow > 0.2f)) { _embers--; fx.Motes(c.Place(x, z), 4, EmberLife, true, Colour(look.GlowCrack), now, ref _d); }
            else if (_spores >= 1 && alive > 0.5f && soil.Z < 0.3f && soil.Y < 0.5f) { _spores--; fx.Motes(c.Place(x, z), 5, SporeLife, false, Colour(look.Spores), now, ref _d); }
        }
        _spores = MathF.Min(_spores, 4); _embers = MathF.Min(_embers, 4); // ground that has none of either doesn't pile them up
        // Vents: the nearest districts' middles within a kilometre and a half, a breath every VentEvery seconds.
        if (g.Vents == 0 || LandMap.Current is not { } map || (_vents += (float)dt) < VentEvery) return; _vents = 0; var smoke = Colour(look.Char) * 3f; var done = 0;
        foreach (var v in map.Districts)
        {
            if (done >= g.Vents) break; double vx = v.X, vz = v.Y; if (Math.Abs(vx - c.OriginX - focus.X) > 1500 || Math.Abs(vz - c.OriginZ - focus.Z) > 1500) continue;
            fx.Vent(c.Place(vx, vz), 6, VentLife, smoke, now, ref _d); done++;
        }
    }

    private static Vector3 Colour(float[] a) => new(a[0], a[1], a[2]);

    public void Dispose() { }
}
