using System.Numerics;
using Dirtside.Live;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Places;

/// <summary>
/// Ore you can tell apart (Build 3, item 13): on every field our side has found, lumps of rock in that ore's own colour (planet.json, the same as the map,
/// crates and labels). More of them towards the middle, and fewer as the field is dug out, in steps (planet.json oreLook) steps; a field dug
/// out keeps a few grey stones. Fields nobody of ours has found show nothing. Only the picture: it decides nothing.
/// v0.1.3 (look, playtest #24): the lumps are broken lumps of rock (BoxShape.Lump, ore_lump.*), coal shining a little, the faces turned up catching the ore's glint; no more black
/// boxes with pale slabs on top. The faint edge of a found field stays flat pieces on the ground.
/// </summary>
public sealed class OreYard : ILivePart
{
    private sealed class Site { public int Step = -1; public bool Found, Seen; public required BoxLot Lot, Edge; public BoxLot? Ring; public PatchNow Patch; }
    /// <summary>v0.1.2 (ui-build W4; B5 item 1): set by the build bar each frame: an Ore Mine is in hand, and the field under its ghost (-1: none). While it is, every found field's
    /// edge is drawn bright (oreLook.ringPlacing), the one under the ghost brightest. The picture only.</summary>
    public static bool Placing; public static int PlacingPatch = -1;
    /// <summary>v0.3.4 (v034-stores, B11): the goods the mine row in hand digs (BuildingInfo.Digs; null: every good but stone): only those fields are drawn bright.</summary>
    public static Good[]? PlacingDigs; private Good[]? _brightDigs;
    private static bool Digs(Good[]? digs, Good g) => digs is { } d ? Array.IndexOf(d, g) >= 0 : g != Good.Stone;
    private bool _bright; private int _brightPatch = -2;
    private readonly BoxPass? _pass, _rocks; private readonly IWar? _war; private readonly PatchNow[] _patches = new PatchNow[Sim.PlanetMap.MostFields]; private readonly Dictionary<int, Site> _sites = []; private readonly BattleData.OreLookData _look; private int _lumps; private bool _ran;
    private static readonly Vector3 Stone = new(0.16f, 0.15f, 0.14f);
    /// <summary>v0.1.1 (A3 note 19): by good, the colour of the top of each lump (planet.json "glint"; null: none), and the faint ring at a found field's edge (oreLook ringColour, ringWidth).</summary>
    private readonly Vector3?[] _glint = new Vector3?[16]; private readonly Vector3? _ring;

    public string Name => "ore";
    public int Order => 61;
    public string? Summary => _pass is null ? null : $"{_sites.Count} ore fields shown, {_lumps} lumps";

    public OreYard(LiveContext c)
    {
        _look = Look(c.Sim); foreach (var o in Ores(c.Sim)) if ((uint)o.Good < (uint)_glint.Length && _glint[(int)o.Good] is null) _glint[(int)o.Good] = WarLook.Hex(o.Glint); _ring = WarLook.Hex(_look.RingColour); if (c.Sim is not IWar { AtWar: true } war) return; _war = war; _pass = new BoxPass(c.Gpu, c.Renderer.Lighting); _pass.SetOrigin(c.OriginX, c.OriginZ); c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass);
        _rocks = new BoxPass(c.Gpu, c.Renderer.Lighting, BoxShape.Lump); _rocks.SetOrigin(c.OriginX, c.OriginZ); c.Renderer.Opaque.Add(_rocks); c.Renderer.Casters.Add(_rocks);
    }

    private static BattleData.OreLookData Look(ISim sim)
    {
        if (sim is IChanging { Data: { } d }) return d.Planet.Look;
        try { return BattleData.Load().Planet.Look; } catch (Exception e) when (e is IOException or FormatException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException) { return new(); }
    }

    private static BattleData.OreData[] Ores(ISim sim)
    {
        if (sim is IChanging { Data: { } d }) return d.Planet.Ores;
        try { return BattleData.Load().Planet.Ores; } catch (Exception e) when (e is IOException or FormatException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException) { return []; }
    }

    public void OnTick(LiveContext c)
    {
        if (_pass is null || _rocks is null || _war is null || !c.Due(c.Sim.Tick - 1, 40) && _ran) return; _ran = true;
        var n = _war.CopyPatches(_patches); foreach (var s in _sites.Values) s.Seen = false;
        for (var i = 0; i < n; i++)
        {
            ref readonly var p = ref _patches[i]; if (!p.Found) continue; var step = Step(p.Left, p.Full, _look.Steps);
            if (!_sites.TryGetValue(p.Number, out var s)) { _sites[p.Number] = s = new Site { Lot = new BoxLot(), Edge = new BoxLot() }; _rocks.Lots.Add(s.Lot); _pass.Lots.Add(s.Edge); }
            s.Seen = true; s.Patch = p; if (s.Step == step && s.Found) continue; s.Step = step; s.Found = true; Build(c, s, p); _pass.Changed(); _rocks.Changed(); _brightPatch = -2; // a field found while placing gets its bright edge too
        }
        foreach (var (_, s) in _sites) if (!s.Seen && (s.Lot.Boxes.Count > 0 || s.Edge.Boxes.Count > 0)) { s.Lot.Boxes.Clear(); s.Edge.Boxes.Clear(); s.Step = -1; s.Found = false; _pass.Changed(); _rocks.Changed(); } // found again later: built again then
        _lumps = 0; foreach (var s in _sites.Values) _lumps += s.Lot.Boxes.Count;
    }

    public void Frame(LiveContext c) { _pass?.SetOrigin(c.OriginX, c.OriginZ); _rocks?.SetOrigin(c.OriginX, c.OriginZ); Bright(c); }

    /// <summary>v0.1.2 (ui-build W4): the bright field edges while an Ore Mine is in hand, made again only when that changes (or the field under the ghost does).</summary>
    private void Bright(LiveContext c)
    {
        if (_pass is null) return; var want = Placing; var patch = want ? PlacingPatch : -1; var digs = want ? PlacingDigs : null; if (want == _bright && patch == _brightPatch && ReferenceEquals(digs, _brightDigs)) return; _bright = want; _brightPatch = patch; _brightDigs = digs;
        var look = _look.RingPlacing ?? new BattleData.RingPlacingData(); var ink = WarLook.Hex(look.Colour) ?? new Vector3(1, 0.95f, 0.72f);
        foreach (var s in _sites.Values)
        {
            if (s.Ring is { } old) { _pass.Lots.Remove(old); old.Boxes.Clear(); }
            if (!want || !s.Found || look.Width <= 0 || !Digs(digs, s.Patch.Good)) continue; /* v0.3.4 (v034-stores): only fields it digs */ var lot = s.Ring ??= new BoxLot(); var p = s.Patch; var under = p.Number == patch;
            lot.X = p.X; lot.Z = p.Z; lot.Y = c.Sim.Ground(p.X, p.Z); lot.Radius = p.Radius + 2; lot.Height = 2;
            var pieces = Math.Clamp((int)(MathF.Tau * p.Radius / 2), 16, 220); var along = MathF.Tau * p.Radius / pieces * 0.42f; var width = look.Width * (under ? 1.5f : 1); var shade = under ? 1f : 0.75f;
            for (var i = 0; i < pieces; i++) { var a = i * MathF.Tau / pieces; float x = MathF.Cos(a) * p.Radius, z = MathF.Sin(a) * p.Radius; var y = c.Sim.Ground(p.X + x, p.Z + z) - lot.Y + 0.02f; lot.Boxes.Add(new Box { At = new Vector4(x, y, z, -a), Half = new Vector4(width / 2, 0.05f, along, 0), Colour = new Vector4(ink * shade, 0.95f) }); }
            lot.Big = Math.Min(lot.Boxes.Count, 12); _pass.Lots.Add(lot);
        }
        _pass.Changed();
    }

    /// <summary>Which of the steps a field is at: 0 dug out, steps when full. Never rises as Left falls.</summary>
    public static int Step(int left, int full, int steps) { steps = Math.Max(1, steps); return left <= 0 || full <= 0 ? 0 : (int)MathF.Ceiling(Math.Clamp(left / (float)full, 0, 1) * steps); }

    /// <summary>How many lumps a field shows: none unfound, the few grey stones when dug out, else its area's worth times its step. Never rises as Left falls.</summary>
    public static int Lumps(float radius, int left, int full, bool found, BattleData.OreLookData look)
    {
        if (!found || !(radius > 0) || !float.IsFinite(radius)) return 0; var steps = Math.Max(1, look.Steps); var step = Step(left, full, steps); var empty = Math.Max(0, look.EmptyLumps); if (step == 0) return empty;
        var most = MathF.PI * radius * radius / 100 * MathF.Max(0, look.LumpsPer100m2); return Math.Clamp((int)MathF.Round(most * step / steps), empty, 600);
    }

    private void Build(LiveContext c, Site site, in PatchNow p)
    {
        var lot = site.Lot; lot.Boxes.Clear(); lot.X = p.X; lot.Z = p.Z; lot.Y = c.Sim.Ground(p.X, p.Z); lot.Radius = p.Radius + 2; lot.Height = 2;
        var edge = site.Edge; edge.Boxes.Clear(); edge.X = lot.X; edge.Z = lot.Z; edge.Y = lot.Y; edge.Radius = lot.Radius; edge.Height = lot.Height;
        var count = Lumps(p.Radius, p.Left, p.Full, true, _look); var empty = Step(p.Left, p.Full, _look.Steps) == 0; var ink = empty ? Stone : WarLook.Of(p.Good); var d = new Dice((ulong)(uint)p.Number * 7919 + 17);
        // v0.1.3 (look, #24): coal is smooth and shines a little; iron and copper ore are rough rock. The faces turned up catch the ore's glint (planet.json "glint").
        var glint = !empty && (uint)p.Good < (uint)_glint.Length && _glint[(int)p.Good] is not null ? 0.35f : 0f; var rough = empty ? 0.9f : p.Good == Good.Coal ? 0.38f : 0.8f;
        float small = MathF.Max(0.05f, _look.LumpSmall), big = MathF.Max(small, _look.LumpBig), rim = Math.Clamp(_look.Rim, 0, 1);
        for (var i = 0; i < count; i++)
        {
            // Most lie towards the middle; a share (rim) is scattered out to the edge. The same field always gives the same lumps, in the same order, so thinning only takes some away.
            var a = d.Range(0, MathF.Tau); var u = d.Unit(); var r = d.Unit() < rim ? p.Radius * (0.6f + 0.4f * u) : p.Radius * 0.75f * u; var x = MathF.Cos(a) * r; var z = MathF.Sin(a) * r;
            var size = d.Range(small, big); var h = size * d.Range(0.7f, 1.6f); var sink = h * d.Range(0.25f, 0.5f); var y = c.Sim.Ground(p.X + x, p.Z + z) - lot.Y - sink;
            var turn = d.Range(0, MathF.Tau); float hx = size * d.Range(0.7f, 1.2f), hz = size * d.Range(0.6f, 1.1f); lot.Boxes.Add(new Box { At = new Vector4(x, y, z, turn), Half = new Vector4(hx, h, hz, glint), Colour = new Vector4(ink * d.Range(0.8f, 1.15f), rough) });
        }
        // v0.1.1 (note 19): a faint ring on the ground at the field's edge, in short flat pieces.
        if (_ring is { } ring && _look.RingWidth > 0)
        {
            var pieces = Math.Clamp((int)(MathF.Tau * p.Radius / 3), 12, 160); var along = MathF.Tau * p.Radius / pieces * 0.36f;
            for (var i = 0; i < pieces; i++) { var a = i * MathF.Tau / pieces; float x = MathF.Cos(a) * p.Radius, z = MathF.Sin(a) * p.Radius; var y = c.Sim.Ground(p.X + x, p.Z + z) - lot.Y; edge.Boxes.Add(new Box { At = new Vector4(x, y, z, -a), Half = new Vector4(_look.RingWidth / 2, 0.04f, along, 0), Colour = new Vector4(ring * 0.55f, 0.9f) }); }
        }
        lot.Big = Math.Min(lot.Boxes.Count, 12); edge.Big = Math.Min(edge.Boxes.Count, 12);
    }

    public void Dispose() { _pass?.Dispose(); _rocks?.Dispose(); }
}
