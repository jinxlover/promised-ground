using System.Numerics;
using Dirtside.Assets;
using Dirtside.Gfx;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Render.Rt;
using Dirtside.Sim;

namespace Dirtside.Effects;

// v0.3.10 (v0310-picture, issue 89): what our aircraft drop, each with its own model, and the rounds in the rays' scene: until now nothing that fell cast a sun shadow on a card that traces rays.
// Nothing is made per frame, tick or round.
public sealed partial class RoundsPart
{
    private readonly CraftView[] _nearCraft = new CraftView[64];

    /// <summary>What a Sparrow lets go: it falls on its fins, with no light and no streak of its own.</summary>
    private static bool Dropped(RoundKind kind) => kind is RoundKind.SmallBomb or RoundKind.FireCan or RoundKind.SmokeCan or RoundKind.BigBomb;

    /// <summary>The rules send a Sparrow's plain bombs and the ship's bombing run as one kind (RoundKind.FlightBomb). A Sparrow's is the one that left beside a Sparrow: it falls as the bomb that hung there.</summary>
    private bool FromSparrow(LiveContext c, in RoundView r)
    {
        if (c.Sim is not IWar war) return false; var n = war.CopyCraft(_nearCraft);
        for (var i = 0; i < n; i++)
        {
            ref readonly var v = ref _nearCraft[i]; if (v.Kind != CraftKind.Sparrow) continue; var near = 12 + v.Speed / ISimView.TicksPerSecond; double dx = v.ToX - r.FromX, dy = v.ToY - r.FromY, dz = v.ToZ - r.FromZ;
            if (dx * dx + dy * dy + dz * dz < near * near) return true;
        }
        return false;
    }

    /// <summary>One lump of clinker, tumbling, as bright as its streak.</summary>
    private void Lump(Vector3 from, Vector3 to, float flight, float t, float tBefore, float seed, Vector4 light)
    {
        if (t <= 0 || t > flight || !_pass.Has(FxRounds.ClinkerLump)) return; tBefore = Math.Clamp(tBefore, 0, t); var axis = Vector3.Normalize(new Vector3(MathF.Cos(seed), 0.4f, MathF.Sin(seed)));
        _pass.Add(FxRounds.ClinkerLump, RoundPath.At(from, to, flight, t), Quaternion.CreateFromAxisAngle(axis, seed + 7 * t), RoundPath.At(from, to, flight, tBefore), Quaternion.CreateFromAxisAngle(axis, seed + 7 * tBefore), Vector4.Zero, light);
    }
}

public sealed unsafe partial class FxRounds
{
    private readonly Blas?[] _rays = new Blas?[Models.Length]; private readonly BlasSource?[] _raySource = new BlasSource?[Models.Length]; private readonly Vector3[] _rayTone = new Vector3[Models.Length]; private bool _rayDue;

    /// <summary>Its model was loaded.</summary>
    public bool Has(int model) => _levels[model].Length > 0;

    /// <summary>At the start: what rays hit of a model, built with the others' the first time the scene is filled.</summary>
    private void RaysOf(int m, Model model)
    {
        if (!_gpu.HasRays || MeshPass.RayMesh(model) is not { } mesh) return; _raySource[m] = new BlasSource(mesh.Positions, mesh.Indices); _rayTone[m] = mesh.Colour; _rayDue = true;
    }

    /// <summary>Every round in the air where it is drawn. Marked still as well as moving: far from where the camera looks the sun's rays ask only for still things (rt.glsl), and a bomb's shadow must run up to
    /// meet it from anywhere. A thing thinner than a hand casts nothing worth a ray.</summary>
    public void AddRays(RayScene scene, in FrameInfo frame)
    {
        if (_rayDue)
        {
            _rayDue = false; var which = new List<int>(); var sources = new List<BlasSource>(); for (var m = 0; m < _raySource.Length; m++) if (_raySource[m] is { } s) { which.Add(m); sources.Add(s); _raySource[m] = null; }
            var made = Blas.BuildMany(_gpu, sources); for (var i = 0; i < made.Length; i++) _rays[which[i]] = made[i];
        }
        for (var i = 0; i < _n; i++)
        {
            ref readonly var o = ref _ones[i]; if (_rays[o.Model] is not { } mesh || _radius[o.Model] < 0.15f || !scene.InRange(o.At, _radius[o.Model])) continue;
            var world = Matrix4x4.CreateFromQuaternion(o.Turn); world.Translation = o.At; scene.Add(mesh, world, RayScene.Static | RayScene.Rigid, _rayTone[o.Model]);
        }
    }
}
