using System.Numerics;
using System.Text.Json;
using Dirtside.Live;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>Draws the simulation's places (<see cref="PlaceView"/>): buildings, machines, belts, piles, coffins, trenches. A kind is found by its
/// name: assets/places/&lt;name&gt;.place. A battle without places gets <see cref="TestBastion"/>.</summary>
public sealed class PlacesPart : ILivePart, IFrameLights
{
    /// <summary>Where smoke comes out just now, for whoever wants to draw better smoke than <see cref="PlaceSmokePass"/> (world metres, picture space).</summary>
    public readonly record struct SmokeAsk(Vector3 At, float Radius, float Strength, float Soot, int Place);

    private sealed class KindDraw { public PlaceModel? Model; public int Index; public PlaceInstance[] Items = new PlaceInstance[16]; public int Count; public bool StillChanged; public float Idle; }
    private struct Held { public int Id, Version, Seen; public ushort Kind; public float Busy, Full, OldBusy, OldFull, WantBusy, WantFull, Phase, OldPhase, DrawnPhase, Seed, Y; public bool New; }

    private static readonly (string Word, Vector3 Colour)[] Looks = [("coal", new(0.20f, 0.20f, 0.23f)), ("copper", new(0.75f, 0.85f, 0.70f)), ("iron", new(1.05f, 0.56f, 0.38f)), ("stone", new(1.6f, 1.55f, 1.45f)), ("slag", new(0.5f, 0.45f, 0.42f)), ("sulph", new(1.9f, 1.6f, 0.5f)), ("salt", new(2.4f, 2.4f, 2.4f)), ("clay", new(1.3f, 0.8f, 0.5f)), ("sand", new(1.9f, 1.6f, 1.2f))];
    private readonly PlacePass _pass; private readonly PlaceSmokePass _smoke; private readonly List<KindDraw> _kinds = []; private readonly Dictionary<string, KindDraw?> _byName = []; private readonly List<KindDraw?> _ofSim = []; private readonly List<string> _missing = []; private readonly List<float> _sizes = []; private readonly Dictionary<string, (string Model, float Across)> _stands = [];
    private readonly Dictionary<int, int> _at = []; private Held[] _held = new Held[64]; private PlaceView[] _view = new PlaceView[64]; private int _count, _round; private bool _ordered; private (string[] Kinds, string[] Items, PlaceView[] Places)? _test; private bool _extrasChanged = true;
    private readonly List<(KindDraw Kind, PlaceInstance Item)> _extras = []; private readonly KindDraw? _scaffold, _rubble; private readonly List<(Vector3 At, float Strength, float Radius)> _lights = []; private readonly List<SmokeAsk> _asks = [];

    /// <summary>The live part of this run, so other parts can ask it (smoke, fires).</summary>
    public static PlacesPart? Current { get; private set; }
    public IReadOnlyList<SmokeAsk> Smokes => _asks;
    /// <summary>Draw the plain chimney smoke (off when the effects draw <see cref="Smokes"/>).</summary>
    public bool OwnSmoke { get => _smoke.On; set => _smoke.On = value; }

    public string Name => "places";
    public int Order => 60;
    public string? Summary => FormattableString.Invariant($"{_count} places, {_pass.LastDrawn} in view, {_pass.LastTriangles / 1000}k triangles, {_smoke.Count} stacks") + (_missing.Count > 0 ? $"; no model for: {string.Join(", ", _missing)}" : "");

    public PlacesPart(LiveContext c)
    {
        using (var names = JsonDocument.Parse(File.ReadAllText(PlaceModel.PathOf("x").Replace("x.place", "names.json")))) foreach (var n in names.RootElement.GetProperty("stands").EnumerateObject()) _stands[n.Name] = (n.Value[0].GetString()!, n.Value[1].GetSingle());
        var r = c.Renderer; _pass = new PlacePass(c.Gpu, r.Lighting, new LayerTextures(c.Gpu)) { NearPixels = c.Quality.LodPixels * 0.85f }; _smoke = new PlaceSmokePass(c.Gpu, r.Lighting);
        r.Casters.Add(_pass); r.Casters.Add(_pass.Moving); r.Moving.Add(_pass.Moving); r.Opaque.Add(_pass); r.Opaque.Add(_smoke); r.Lights.Add(this); _scaffold = Find("bastion_scaffold"); _rubble = Find("bastion_rubble"); Current = this;
    }

    /// <summary>assets/places/names.json: which model stands for a kind that has none of its own, and how many metres across it should be.</summary>
    private (string Model, float Across) Stand(string name) => _stands.GetValueOrDefault(name);

    private KindDraw? Find(string name)
    {
        if (_byName.TryGetValue(name, out var k)) return k;
        // The rules may call a machine "drill"; its model is "machine_drill".
        var file = new[] { Stand(name).Model ?? name, name, "machine_" + name, "bastion_" + name, "store_" + name, "trench_" + name, "coffin_" + name }.FirstOrDefault(PlaceModel.Exists);
        if (file is null) { _missing.Add(name); return _byName[name] = null; }
        if (file != name && _byName.TryGetValue(file, out k)) return _byName[name] = k;
        var m = PlaceModel.Load(PlaceModel.PathOf(file), _pass.Textures.Tiles); k = new KindDraw { Model = m, Index = _pass.Add(m), Idle = file == "bastion_tower" ? 0.35f : 0 }; _kinds.Add(k); return _byName[name] = _byName[file] = k;
    }

    public void OnTick(LiveContext c)
    {
        var places = c.Sim.Places;
        if (places.Length == 0 && (_test is not null || _count == 0 && c.Sim is StandIn)) { _test ??= TestBastion.Build(); places = _test.Value.Places; }
        else if (_test is not null) { _test = null; _ofSim.Clear(); _sizes.Clear(); _count = 0; }
        while (_ofSim.Count < (_test?.Kinds.Length ?? c.Sim.Kinds.Count)) { var i = _ofSim.Count; var kind = _test is { } t ? Find(t.Kinds[i]) : c.Sim.Kinds[i].IsPlace ? Find(c.Sim.Kinds[i].Name) : null; _ofSim.Add(kind); _sizes.Add(_test is null && kind?.Model is { } m && Stand(c.Sim.Kinds[i].Name) is { Across: > 0 } st ? st.Across / MathF.Max(m.Max.X - m.Min.X, m.Max.Z - m.Min.Z) : 1); }
        if (_view.Length < places.Length) { var n = (int)BitOperations.RoundUpToPowerOf2((uint)places.Length); Array.Resize(ref _view, n); Array.Resize(ref _held, n); }

        // Usually the same places in the same order: match by position, and only look them up when that fails.
        _ordered = places.Length == _count; for (var i = 0; _ordered && i < _count; i++) _ordered = _held[i].Id == places[i].Id && _held[i].Kind == places[i].Kind;
        if (!_ordered)
        {
            _at.Clear(); var old = _held.AsSpan(0, _count).ToArray(); for (var i = 0; i < old.Length; i++) _at[old[i].Id] = i;
            for (var i = 0; i < places.Length; i++)
            {
                if (_at.TryGetValue(places[i].Id, out var j) && old[j].Kind == places[i].Kind) { _held[i] = old[j]; continue; }
                var seed = (uint)places[i].Id * 2654435761u; _held[i] = new Held { Id = places[i].Id, Kind = places[i].Kind, Seed = (seed >> 8) / 16777216f, Busy = places[i].Busy, Full = places[i].Full, New = true }; _held[i].Phase = _held[i].OldPhase = _held[i].DrawnPhase = places[i].Kind < _ofSim.Count && _ofSim[places[i].Kind]?.Model?.Parts.Any(p => p.Type == PartMotion.Ride) == true ? 0 : _held[i].Seed * 13f;
            }
            foreach (var k in _kinds) k.StillChanged = true;
            _extrasChanged = true;
        }
        _count = places.Length; places.CopyTo(_view); _round++;
        for (var i = 0; i < _count; i++)
        {
            ref var h = ref _held[i]; ref var v = ref _view[i]; var k = v.Kind < _ofSim.Count ? _ofSim[v.Kind] : null; if (k is null) continue;
            if (h.New || h.Version != v.Version) { h.Version = v.Version; h.New = false; k.StillChanged = true; _extrasChanged = true; h.Y = c.Sim.Ground(v.X, v.Z); }
            h.OldBusy = h.Busy; h.OldFull = h.Full; h.OldPhase = h.Phase; h.Busy += (v.Busy - h.Busy) * 0.12f; h.Full += (v.Full - h.Full) * 0.4f; h.Phase += v.Built >= 1 && v.Health > 0.3f ? MathF.Max(h.Busy, k.Idle) / ISimView.TicksPerSecond : 0;
        }
    }

    public void Frame(LiveContext c)
    {
        // Smoke goes over everything solid, whoever was made last.
        var opaque = c.Renderer.Opaque; if (opaque[^1] != _smoke) { opaque.Remove(_smoke); opaque.Add(_smoke); }
        foreach (var k in _kinds) k.Count = 0;
        _lights.Clear(); _asks.Clear(); _smoke.Clear(); var items = _test?.Items ?? c.Sim.Items; if (_extrasChanged) { _extras.Clear(); }
        for (var i = 0; i < _count; i++)
        {
            ref var h = ref _held[i]; ref var v = ref _view[i]; var k = v.Kind < _ofSim.Count ? _ofSim[v.Kind] : null; if (k?.Model is not { } m) continue;
            var busy = float.Lerp(h.OldBusy, h.Busy, c.Blend); var phase = float.Lerp(h.OldPhase, h.Phase, c.Blend); var works = v.Built >= 1 && v.Health > 0.25f ? 1f : 0f; var size = v.Kind < _sizes.Count ? _sizes[v.Kind] : 1; var at = new Vector3((float)(v.X - c.OriginX), h.Y, (float)(v.Z - c.OriginZ));
            if (c.Time == c.PreviousTime) h.DrawnPhase = phase;
            Add(k, new PlaceInstance { Place = new Vector4(at, v.Yaw), State = new Vector4(v.Built, v.Health, MathF.Max(busy, k.Idle), float.Lerp(h.OldFull, h.Full, c.Blend)), Move = new Vector4(phase, h.DrawnPhase, h.Seed, 0), Tint = new Vector4(LookOf(v.Holds, items), 0), Light = new Vector4((0.5f + 0.5f * busy) * works, busy * works, size, 0) });
            h.DrawnPhase = phase; var (s, co) = MathF.SinCos(v.Yaw); Vector3 World(Vector3 p) { p *= size; return at + new Vector3(p.X * co + p.Z * s, p.Y, -p.X * s + p.Z * co); }
            if (works > 0) for (var j = 0; j < m.Smokes.Count; j++) { var q = m.Smokes[j]; if (busy > 0.02f) Ask(World(q.At), q.Radius, q.Strength * busy, h.Seed + j * 0.31f, 0.9f, v.Id); }
            if (v.Built >= 1 && v.Health is > 0.02f and < 0.5f && m.Max.Y > 3) Ask(World((m.Min + m.Max) * 0.5f + Vector3.UnitY * m.Max.Y * 0.05f), 0.9f, 0.9f - v.Health, h.Seed + 0.77f, 1f, v.Id);
            if (works > 0) foreach (var q in m.Lights) if (q.Always < 0.05f && q.Strength > 1) _lights.Add((World(q.At), q.Strength * busy, q.Radius));
            if (_extrasChanged) Extras(m, v, at);
        }
        foreach (var (k, item) in _extras) Add(k, item);
        if (_extrasChanged) { if (_scaffold is not null) _scaffold.StillChanged = true; if (_rubble is not null) _rubble.StillChanged = true; _extrasChanged = false; }
        foreach (var k in _kinds) { _pass.Set(k.Index, k.Items.AsSpan(0, k.Count), k.StillChanged); k.StillChanged = false; }
    }

    private static void Add(KindDraw k, in PlaceInstance item) { if (k.Count == k.Items.Length) Array.Resize(ref k.Items, k.Count * 2); k.Items[k.Count++] = item; }
    private void Ask(Vector3 at, float radius, float strength, float seed, float soot, int place) { _asks.Add(new SmokeAsk(at, radius, strength, soot, place)); _smoke.Add(at, radius, strength, seed, soot); }

    /// <summary>Scaffolding round what is being built, as high as the work is; rubble at the foot of what is falling down.</summary>
    private void Extras(PlaceModel m, in PlaceView v, Vector3 at)
    {
        var yaw = v.Yaw; Vector3 World(Vector3 p) { var (s, c) = MathF.SinCos(yaw); return at + new Vector3(p.X * c + p.Z * s, p.Y, -p.X * s + p.Z * c); }
        if (v.Built is > 0 and < 1 && m.Max.Y > 2.5f && _scaffold is not null)
        {
            var top = Math.Min(m.Max.Y, v.Built * m.Max.Y + 2f); var w = m.Max.X - m.Min.X; var d = m.Max.Z - m.Min.Z; int nx = Math.Max(1, (int)(w / 2.5f)), nz = Math.Max(1, (int)(d / 2.5f)), ny = Math.Max(1, (int)MathF.Ceiling((top - 0.8f) / 2f)); var mid = (m.Min + m.Max) / 2;
            for (var y = 0; y < ny; y++)
            {
                for (var i = 0; i < nx; i++) { var x = mid.X + (i - (nx - 1) / 2f) * 2.5f; Pole(new Vector3(x, y * 2f, m.Max.Z + 0.15f), 0); Pole(new Vector3(x, y * 2f, m.Min.Z - 0.15f), MathF.PI); }
                for (var i = 0; i < nz; i++) { var z = mid.Z + (i - (nz - 1) / 2f) * 2.5f; Pole(new Vector3(m.Max.X + 0.15f, y * 2f, z), MathF.PI / 2); Pole(new Vector3(m.Min.X - 0.15f, y * 2f, z), -MathF.PI / 2); }
            }
            void Pole(Vector3 p, float turn) => _extras.Add((_scaffold!, new PlaceInstance { Place = new Vector4(World(p), yaw + turn), State = new Vector4(1, 1, 0, 1), Move = new Vector4(0, 0, (p.X * 0.37f + p.Y * 0.61f) % 1, 0), Tint = Vector4.One, Light = new Vector4(0, 0, 1, 0) }));
        }
        if (v.Health < 0.4f && v.Built >= 1 && m.Max.Y > 4 && _rubble is not null)
        {
            var n = Math.Max(1, (int)((m.Max.X - m.Min.X) / 5f)); for (var i = 0; i < n; i++) { var p = World(new Vector3((i - (n - 1) / 2f) * 4.6f, 0, m.Max.Z * 0.6f)); _extras.Add((_rubble, new PlaceInstance { Place = new Vector4(p, v.Yaw + i * 1.9f + v.Id), State = new Vector4(1, 1, 0, 1), Move = new Vector4(0, 0, 0.5f, 0), Tint = new Vector4(0.62f, 0.54f, 0.45f, 0), Light = new Vector4(0, 0, 1, 0) })); }
        }
    }

    private static Vector3 LookOf(Cargo holds, IReadOnlyList<string> items)
    {
        if (!holds.Any || holds.Item >= items.Count) return new Vector3(0.9f, 0.8f, 0.7f);
        var name = items[holds.Item]; foreach (var (word, colour) in Looks) if (name.Contains(word, StringComparison.OrdinalIgnoreCase)) return colour;
        return new Vector3(0.9f, 0.8f, 0.7f);
    }

    /// <summary>The two strongest fires near what the camera looks at light what is round them; all other light is in the models.</summary>
    public void AddLights(float time, ref FrameConstants constants)
    {
        var eye = new Vector3(constants.Camera.X, constants.Camera.Y, constants.Camera.Z);
        for (var n = 0; n < 2 && _lights.Count > 0; n++)
        {
            var best = 0; for (var i = 1; i < _lights.Count; i++) if (Score(_lights[i]) > Score(_lights[best])) best = i;
            var l = _lights[best]; _lights.RemoveAt(best); var slot = (int)constants.Jitter.W; if (slot >= FrameLighting.MaxPointLights - 4 || l.Strength < 0.1f) return;
            var flicker = 0.88f + 0.12f * MathF.Sin(time * 11f + best) * MathF.Sin(time * 7.3f); constants.PointLights[slot * 2] = new Vector4(l.At, l.Radius * 2.4f); constants.PointLights[slot * 2 + 1] = new Vector4(new Vector3(1f, 0.36f, 0.08f) * 26f * l.Strength * flicker, 0); constants.Jitter.W = slot + 1;
        }
        float Score((Vector3 At, float Strength, float Radius) l) => l.Strength / (1 + Vector3.DistanceSquared(l.At, eye));
    }

    public void Dispose() { if (Current == this) Current = null; _smoke.Dispose(); _pass.Dispose(); }
}
