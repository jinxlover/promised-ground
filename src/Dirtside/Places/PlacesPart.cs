using System.Numerics;
using System.Text.Json;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Render;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>Draws the simulation's places (<see cref="PlaceView"/>): buildings, machines, belts, piles, trenches. A kind is found by its
/// name: assets/places/&lt;name&gt;.place. A battle without places gets <see cref="TestBastion"/>.</summary>
public sealed partial class PlacesPart : ILivePart, IFrameLights
{
    /// <summary>Where smoke comes out just now, for whoever wants to draw better smoke than <see cref="PlaceSmokePass"/> (world metres, picture space).</summary>
    public readonly record struct SmokeAsk(Vector3 At, float Radius, float Strength, float Soot, int Place);

    private sealed class KindDraw { public PlaceModel? Model; public int Index, Ghost = -1; public PlaceInstance[] Items = new PlaceInstance[16]; public int Count; public bool StillChanged; public float Idle; public ulong Shape, ShapeWas; /* v0.3.10 (v0310-picture): what is drawn of it, strips and hangars only (StripDraw.cs) */ }
    private struct Held { public int Id, Version, Seen, Age; public ushort Kind; public float Busy, Full, OldBusy, OldFull, WantBusy, WantFull, Phase, OldPhase, DrawnPhase, Seed, Y; public bool New; public GrownLook.Growth Grow; }

    private static readonly (string Word, Vector3 Colour)[] Looks = [("coal", new(0.20f, 0.20f, 0.23f)), ("copper", new(0.75f, 0.85f, 0.70f)), ("iron", new(0.95f, 0.46f, 0.28f)), ("stone", new(1.6f, 1.55f, 1.45f)), ("slag", new(0.5f, 0.45f, 0.42f)), ("sulph", new(1.9f, 1.6f, 0.5f)), ("salt", new(2.4f, 2.4f, 2.4f)), ("clay", new(1.3f, 0.8f, 0.5f)), ("sand", new(1.9f, 1.6f, 1.2f))];
    private readonly PlacePass _pass; private readonly PlaceSmokePass _smoke; private readonly List<KindDraw> _kinds = []; private readonly Dictionary<string, KindDraw?> _byName = []; private readonly List<KindDraw?> _ofSim = []; private readonly List<string> _missing = []; private readonly List<float> _sizes = []; private readonly Dictionary<string, (string Model, float Across)> _stands = [];
    private readonly Dictionary<int, int> _at = []; private Held[] _held = new Held[64]; private PlaceView[] _view = new PlaceView[64]; private int _count, _round; private bool _ordered; private (string[] Kinds, string[] Items, PlaceView[] Places)? _test; private bool _extrasChanged = true;
    private readonly List<(KindDraw Kind, PlaceInstance Item)> _extras = []; private readonly KindDraw? _scaffold, _rubble;
    // v0.1.1 (bugwire W4): the glow pieces in the bug works' vents at night, kept from frame to frame.
    private readonly KindDraw _glow; private readonly List<PlaceInstance> _glowItems = []; private int _glowHash; private readonly List<(Vector3 At, float Strength, float Radius, byte Kind)> _lights = []; private readonly List<SmokeAsk> _asks = [];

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
        r.Casters.Add(_pass); r.Casters.Add(_pass.Moving); r.Moving.Add(_pass.Moving); r.Opaque.Add(_pass); r.Opaque.Add(_smoke); r.Lights.Add(this); _scaffold = Find("bastion_scaffold"); _rubble = Find("bastion_rubble"); Current = this; Dirtside.Ground.StripGround.Now = null; /* v0.3.10 (v0310-picture): no strip of an earlier battle */
        if (c.Sim is IWar { AtWar: true }) { _beams = new Effects.FxBeams(c.Gpu, r.Lighting); Effects.ParticleChain.Add(r, _beams); } // v0.1.2 (defences W3): the spotlights' beams
        var glow = GrownLook.GlowModel(); _glow = new KindDraw { Model = glow, Index = _pass.Add(glow) }; _kinds.Add(_glow);
        // Build 5 (item 9, b5-ghosts): the ghosts of what is in hand and what is ordered, drawn over the finished picture.
        if (c.Sim is IWar { AtWar: true } war)
        {
            _war = war; _ghosts = new GhostPass(c.Gpu, r); r.Overlay.Add(_ghosts.Recorder); _ground = c.Sim.Ground; _earth = (c.Sim as IEarthed)?.Earth; _buildings = [.. war.BuildingKinds];
            _infoOf = [.. c.Sim.Kinds.Select(k => { foreach (var b in _buildings) if (k.IsPlace && b.Name == k.Name) return (BuildingInfo?)b; return null; })];
            _simOf = [.. _buildings.Select(b => { for (var i = 0; i < c.Sim.Kinds.Count; i++) if (c.Sim.Kinds[i].IsPlace && c.Sim.Kinds[i].Name == b.Name) return i; return -1; })];
        }
    }

    // ---- Build 5 (item 9, b5-ghosts): ghosts
    /// <summary>v0.1.4 (note 8): the war's ground, so a line's ghost is drawn only where its earth is not cut yet, as deep as its trenches are dug.</summary>
    private readonly Earth? _earth; private float Depth => _earth?.TrenchDepth ?? new Dirtside.Sim.Battle.BattleData.DigInData().Depth;
    private readonly IWar? _war; private readonly GhostPass? _ghosts; private readonly Func<double, double, float> _ground = (_, _) => 0; private readonly BuildingInfo[] _buildings = []; private readonly BuildingInfo?[] _infoOf = []; private readonly int[] _simOf = [];
    private readonly WarYard _shaper = WarYard.Shaper(); private readonly BoxLot _hand = new(); private readonly List<(BoxLot Lot, int Id, float Built, float Seed, bool Waiting)> _queued = []; private readonly List<BoxLot> _spare = []; private int _spareUsed;
    private readonly List<(int Id, int Kind, float X, float Z, float Yaw, float Built, float Seed, bool Waiting)> _queuedModels = []; private readonly BuildingNow[] _all = new BuildingNow[IWar.MostBuildings + 64]; private long _queuedAt = -100;
    private LineDraw.LineLook _lineLook = new();
    /// <summary>The ghosts' pass (null when not at war), for the checks.</summary>
    public GhostPass? Ghosts => _ghosts;

    /// <summary>assets/places/names.json: which model stands for a kind that has none of its own, and how many metres across it should be.</summary>
    private (string Model, float Across) Stand(string name) => _stands.GetValueOrDefault(name);

    /// <summary>The model a kind is drawn with. Build 5 (buildings-wire W4): the kind's own file first, so a names.json stand-in line no longer hides a model made for it.</summary>
    private KindDraw? Find(string name)
    {
        if (_byName.TryGetValue(name, out var k)) return k;
        // The rules may call a machine "drill"; its model is "machine_drill".
        var file = PlaceFiles.Choose(name, Stand(name).Model, PlaceModel.Exists); _fileOf[name] = file;
        if (file is null) { _missing.Add(name); return _byName[name] = null; }
        return _byName[name] = Load(file);
    }
    /// <summary>One file's model, loaded once however many kinds use it.</summary>
    private KindDraw Load(string file)
    {
        if (_files.TryGetValue(file, out var k)) return k;
        var m = PlaceModel.Load(PlaceModel.PathOf(file), _pass.Textures.Tiles); k = new KindDraw { Model = m, Index = _pass.Add(m), Idle = m.Idle }; /* v0.1.1 (bugwire W4): its idle rate from its own head */ _kinds.Add(k); return _files[file] = k;
    }
    /// <summary>Build 5 (buildings-wire W4), for WarYard: the kind's own model shows its goods itself (stacks or heaps that fill), so no piles beside it.</summary>
    public bool ShowsGoods(string kind)
    {
        if (_goodsShown.TryGetValue(kind, out var shown)) return shown; // asked each time a site is rebuilt: worked out once a kind (no LINQ per building)
        return _goodsShown[kind] = Find(kind) is { Model: { } m } && _fileOf.GetValueOrDefault(kind) == kind && m.Parts.Any(p => p.Type is PartMotion.Stack or PartMotion.Heap);
    }
    private readonly Dictionary<string, bool> _goodsShown = [];
    /// <summary>v0.1.3 (look, playtest #24): a building of ours whose model does not show what it holds has it lying beside it, on its right, as that good's own pile model
    /// (pile_&lt;good&gt;.place, filling as the building fills; the plain pile for a good with none). It was a row of plain boxes (a black slab of coal beside the mine).</summary>
    private void GoodsBeside(LiveContext c, in PlaceView v, Vector3 at, float full, float seed, IReadOnlyList<string> items)
    {
        if (v.Side != Side.Humans || v.Built < 1 || v.Health <= 0.001f || !v.Holds.Any || c.Sim is not IWar { AtWar: true } || v.Kind >= _infoOf.Length || _infoOf[v.Kind] is not { } k) return;
        if (k.Does is Purpose.Pile or Purpose.Crate || ShowsGoods(k.Name) || PileOf(v.Holds.Item) is not { Model: not null } pile) return;
        var off = MathF.Max(1, k.HalfWide) + 2.2f; var (s, co) = MathF.SinCos(v.Yaw); double x = v.X + off * co, z = v.Z - off * s;
        Add(pile, new PlaceInstance { Place = new Vector4((float)(x - c.OriginX), c.Sim.Ground(x, z), (float)(z - c.OriginZ), v.Yaw), State = new Vector4(1, 1, 0, Math.Clamp(full, 0.08f, 1)), Move = new Vector4(0, 0, seed + 0.37f, 0),
            Tint = new Vector4(LookOf(v.Holds, items), 0), Light = new Vector4(0, 0, 1, 0) });
    }
    private KindDraw?[]? _pileOf;
    /// <summary>The pile model of a good (by its number), found once: pile_&lt;good&gt;, else the plain pile, else null.</summary>
    private KindDraw? PileOf(int good)
    {
        _pileOf ??= new KindDraw?[64]; if ((uint)good >= (uint)_pileOf.Length) return null; if (_pileOf[good] is { } known) return known;
        var name = (Good)good switch { Good.IronOre => "iron_ore", var g => g.ToString().ToLowerInvariant() }; return _pileOf[good] = Find("pile_" + name) ?? Find("pile");
    }
    /// <summary>Build 5 (buildings-wire W4), for WarYard: the top of the kind's own roof (its roof piece's, else its model's), or null when it has no model of its own.</summary>
    public float? TopOf(string kind)
    {
        if (_tops.TryGetValue(kind, out var top)) return top;
        return _tops[kind] = Find(kind) is { Model: { } m } && _fileOf.GetValueOrDefault(kind) == kind ? (PlaceModel.Exists(kind + "_roof") ? Load(kind + "_roof").Model!.Max.Y : m.Max.Y) : null;
    }
    private readonly Dictionary<string, float?> _tops = [];
    /// <summary>A kind's own model, or null (no stand-in, nothing written to the missing list): the line pieces (poles, pipe lengths, fence posts).</summary>
    private KindDraw? Own(string name) => PlaceModel.Exists(name) ? Load(name) : null;
    /// <summary>v0.1.3 (perf, playtest 13): the same model as a kind drawn wholly as moving (PlacePass.AddMovingTwin): for copies that turn or travel every frame.</summary>
    private KindDraw Twin(KindDraw k) { if (_twins.TryGetValue(k, out var t)) return t; t = new KindDraw { Model = k.Model, Index = _pass.AddMovingTwin(k.Index), Idle = k.Idle }; _kinds.Add(t); return _twins[k] = t; }
    private readonly Dictionary<KindDraw, KindDraw> _twins = [];
    private readonly Dictionary<string, string?> _fileOf = []; private readonly Dictionary<string, KindDraw> _files = [];
    /// <summary>Build 5 (buildings-wire W4), by the rules' kind: its own hand-made ruin (&lt;kind&gt;_ruin.place) and its roof as a piece of its own (the bunker's), or null.</summary>
    private readonly List<KindDraw?> _ruinOf = [], _roofOf = [];
    /// <summary>v0.1.1 (owed-rules), by the rules' kind: its shovelled-shut model (&lt;kind&gt;_filled.place: the bug hole our Engineers filled), or null.</summary>
    private readonly List<KindDraw?> _filledOf = [];
    /// <summary>v0.1.2 (warrenart), by the rules' kind: the second model of its size and its own ruin (a Warren is one of two, by its number: RoomFile.FileOf), or null.</summary>
    private readonly List<KindDraw?> _twoOf = [], _twoRuinOf = [];
    private KindDraw? Pick(KindDraw? k, int kind, int id) => (id & 1) == 1 && kind < _twoOf.Count && _twoOf[kind] is { Model: not null } two ? two : k;

    private int _span = 1; private float _busyEase = 0.12f, _fullEase = 0.4f;
    public void OnTick(LiveContext c)
    {
        _span = Math.Clamp(c.Span, 1, 64); _busyEase = 1f - MathF.Pow(1f - 0.12f, _span); _fullEase = 1f - MathF.Pow(1f - 0.4f, _span); // v0.3.3 (v033-perf 4a): a tick's easing, over the ticks this picture tick covers
        var places = c.Sim.Places;
        if (places.Length == 0 && (_test is not null || _count == 0 && c.Sim is StandIn)) { _test ??= TestBastion.Build(); places = _test.Value.Places; }
        else if (_test is not null) { _test = null; _ofSim.Clear(); _sizes.Clear(); _ruinOf.Clear(); _roofOf.Clear(); _filledOf.Clear(); _twoOf.Clear(); _twoRuinOf.Clear(); _count = 0; _cutStale = true; }
        while (_ofSim.Count < (_test?.Kinds.Length ?? c.Sim.Kinds.Count)) { var i = _ofSim.Count; var kind = _test is { } t ? Find(t.Kinds[i]) : c.Sim.Kinds[i].IsPlace ? Find(c.Sim.Kinds[i].Name) : null; _ofSim.Add(kind); var name = _test is { } t2 ? t2.Kinds[i] : c.Sim.Kinds[i].Name; var file = kind is null ? null : _fileOf.GetValueOrDefault(name);
            _sizes.Add(_test is null && kind?.Model is { } m && Stand(name) is { Across: > 0 } st && file == st.Model ? st.Across / MathF.Max(m.Max.X - m.Min.X, m.Max.Z - m.Min.Z) : 1); // a stand-in is scaled; a kind's own model is made to size
            var ruin = kind is null ? null : PlaceFiles.RuinOf(name, file, PlaceModel.Exists); _ruinOf.Add(ruin is null ? null : Load(ruin)); var roof = kind is null ? null : PlaceFiles.RoofOf(name, file, PlaceModel.Exists); _roofOf.Add(roof is null ? null : Load(roof));
            var filled = kind is null ? null : PlaceFiles.FilledOf(name, file, PlaceModel.Exists); _filledOf.Add(filled is null ? null : Load(filled)); // owed-rules: the hole shovelled shut
            var two = kind is null ? null : PlaceFiles.SecondOf(name, file, PlaceModel.Exists); _twoOf.Add(two is null ? null : Load(two)); var twoRuin = two is null ? null : PlaceFiles.RuinOf(two, two, PlaceModel.Exists); _twoRuinOf.Add(twoRuin is null ? null : Load(twoRuin)); } // v0.1.2 (warrenart): a Warren's second model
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
            ref var h = ref _held[i]; ref var v = ref _view[i]; var k = Pick(v.Kind < _ofSim.Count ? _ofSim[v.Kind] : null, v.Kind, v.Id); if (k is null) continue;
            var age = (int)(v.RuinAge * 64); // Build 5 (buildings-wire W4): a ruin sinks and crumbles in steps of a 64th of ruins.fade
            if (h.New || h.Version != v.Version || h.Age != age) { h.Version = v.Version; h.Age = age; h.New = false; k.StillChanged = true; _extrasChanged = true; h.Y = c.Sim.Ground(v.X, v.Z) + (v.Kind == _hangarKind ? 0 : Ground.StripGround.Over(v.X, v.Z)) /* v0.3.10 (v0310-picture): a crate on an airstrip's planks */; if (_ruinOf[v.Kind] is { } r) r.StillChanged = true; if (_roofOf[v.Kind] is { } f) f.StillChanged = true; if (_twoRuinOf[v.Kind] is { } r2) r2.StillChanged = true; }
            if (k.Model is { Grown: true } && GrownLook.Step(ref h.Grow, v.Built, _span)) k.StillChanged = true; // v0.1.1 (bugwire W1): a grown work's growth, eased between the twentieths
            h.OldBusy = h.Busy; h.OldFull = h.Full; h.OldPhase = h.Phase; h.Busy += (v.Busy - h.Busy) * _busyEase; h.Full += (v.Full - h.Full) * _fullEase; h.Phase += v.Built >= 1 && v.Health > 0.3f ? MathF.Max(h.Busy, k.Idle) * _span / ISimView.TicksPerSecond : 0; // v0.3.3 (v033-perf 4a): over a 2x/4x batch's ticks
        }
        CrateFills(c); // v0.1.2 (crates W2): each crate's bays (Crowd/CrateDraw.cs)
        CutTick(c); // v0.1.2 (cutaway W3): the enterable buildings, our men's floors in them, flags and eggs (PlacesPart.Cut.cs)
    }

    public void Frame(LiveContext c)
    {
        // Smoke goes over everything solid, whoever was made last.
        var opaque = c.Renderer.Opaque; if (opaque[^1] != _smoke) { opaque.Remove(_smoke); opaque.Add(_smoke); }
        foreach (var k in _kinds) k.Count = 0;
        _lights.Clear(); _asks.Clear(); _smoke.Clear(); _glowItems.Clear(); var look = GrownLook.Now; var night = GrownLook.Night(c.Renderer.Day?.SunHeight ?? GrownLook.HeightOf(c.Renderer.Sun.Direction), look); /* v0.1.2 (night W1, B4 critic 1): the SUN's height, never the moon's */ var items = _test?.Items ?? c.Sim.Items; if (_extrasChanged) { _extras.Clear(); }
        var eye = c.Camera.Position(c.Aspect); var roofFrom = InterfaceData.Now.Bunker.RoofFrom; var roofs = 0;
        CutFrame(c, eye); var piecesHash = 0; // v0.1.2 (cutaway W3): each enterable building's cut, eased (PlacesPart.Cut.cs)
        // v0.1.2 (night W1, B4 2): at night our lamps light what is round them, brighter as the night falls (look.day.ourLamps); never dimmed by an alarm (the owner: no alarms).
        var dayLook = (c.Sim as Dirtside.Sim.Battle.IChanging)?.Data.Look.Day; var dark = c.Renderer.Day?.Night ?? 0; var lampsLit = dark * MathF.Max(0, dayLook?.OurLamps ?? 0); _slots = Math.Clamp(dayLook?.LampSlots ?? 2, 0, FrameLighting.MaxPointLights);
        if (dark > 0.01f && dayLook is { Headlamps: > 0 }) Headlamps(c, dark * dayLook.Headlamps);
        Defences(c, dark); // v0.1.2 (defences W3): wire, traps, the spotlights' heads, pools and beams (DefenceDraw.cs)
        Strips(c, eye, dark); // v0.3.10 (v0310-picture): the airstrips, their lanes and crossing boards (StripDraw.cs)
        Mounts(c); // v0.3.4 (contract; v034-sky: Places/MountDraw.cs): the turning gun mounts (IWar.CopyMounts)
        GroundItems(c); // v0.1.2 (sergeant W5): men's things lying on the ground (GroundItemsDraw.cs)
        for (var i = 0; i < _count; i++)
        {
            ref var h = ref _held[i]; ref var v = ref _view[i]; var k = Pick(v.Kind < _ofSim.Count ? _ofSim[v.Kind] : null, v.Kind, v.Id); if (k?.Model is not { } m) continue;
            if (v.Kind < _infoOf.Length && _infoOf[v.Kind] is { } info && info.Does.IsLine()) continue; // Build 5: lines are drawn piece by piece (LinePieces), never one model in the middle
            if (v.Health <= 0.001f && v.Built >= 1) { CutFallen(v.Id); Ruin(c, k, m, h, v); continue; } // Build 5 (buildings-wire W4): its own ruin, fading
            var cut = CutOf(v.Id, out var cutAt); if (cutAt >= 0) _cut.Items[cutAt].Foot = h.Y; // v0.1.2 (cutaway W3): cut away when close, in sight, with our men inside or picked
            if (m.Grown) { GrownWork(c, k, m, ref h, v, eye, night, look, cut); RoomPiecesDraw(cutAt, v, new Vector3((float)(v.X - c.OriginX), h.Y, (float)(v.Z - c.OriginZ)), h.Seed, ref piecesHash); continue; }
            if (v.Kind == _hangarKind && Hangar(c, h, v, eye, dark, lampsLit)) continue; /* v0.3.10 (v0310-picture): a hangar's stages, apron, lamps, winches, trolleys (StripDraw.cs) */
            if (StandingCrate(c, ref h, v)) continue; // v0.1.2 (crates W2): an ammo crate, bay by bay (Crowd/CrateDraw.cs) // v0.1.1 (bugwire W1, W4): a bug work grows, mists and glows; no scaffold, rubble, lamps or smoke
            var busy = float.Lerp(h.OldBusy, h.Busy, c.Between); var phase = float.Lerp(h.OldPhase, h.Phase, c.Between); var works = v.Built >= 1 && v.Health > 0.25f ? 1f : 0f; var size = v.Kind < _sizes.Count ? _sizes[v.Kind] : 1; var at = new Vector3((float)(v.X - c.OriginX), h.Y, (float)(v.Z - c.OriginZ));
            if (c.Time == c.PreviousTime) h.DrawnPhase = phase;
            _kindItem = new PlaceInstance { Place = new Vector4(at, v.Yaw), State = new Vector4(v.Built, v.Health, MathF.Max(busy, k.Idle), float.Lerp(h.OldFull, h.Full, c.Between)), Move = new Vector4(phase, h.DrawnPhase, h.Seed, 0), Tint = new Vector4(LookOf(v.Holds, items), 0), Light = new Vector4((0.5f + 0.5f * busy) * works, busy * works, size, 0), Cut = cut with { W = v.Side == Side.Humans ? 0 : 1 } }; Add(k, _kindItem); /* v0.1.3 (look, #8/#32): Cut.W 1, theirs: no night light for our side (place.frag) */ RoomPiecesDraw(cutAt, v, at, h.Seed, ref piecesHash); GoodsBeside(c, v, at, float.Lerp(h.OldFull, h.Full, c.Between), h.Seed, items);
            h.DrawnPhase = phase; var (s, co) = MathF.SinCos(v.Yaw); Vector3 World(Vector3 p) { p *= size; return at + new Vector3(p.X * co + p.Z * s, p.Y, -p.X * s + p.Z * co); }
            if (works > 0) for (var j = 0; j < m.Smokes.Count; j++) { var q = m.Smokes[j]; if (busy > 0.02f) Ask(World(q.At), q.Radius, q.Strength * busy, h.Seed + j * 0.31f, 0.9f, v.Id); }
            if (v.Built >= 1 && v.Health is > 0.02f and < 0.5f && m.Max.Y > 3 && v.Side != Side.Bugs) Ask(World((m.Min + m.Max) * 0.5f + Vector3.UnitY * m.Max.Y * 0.05f), 0.9f, 0.9f - v.Health, h.Seed + 0.77f, 1f, v.Id);
            if (works > 0) foreach (var q in m.Lights) if (q.Always < 0.05f && q.Strength > 1) _lights.Add((World(q.At), q.Strength * busy, q.Radius, LightFire));
                else if (q.Always >= 0.05f && lampsLit > 0.01f && v.Side != Side.Bugs) _lights.Add((World(q.At), q.Strength * MathF.Max(q.Always, busy) * lampsLit, q.Radius, LightLamp)); // v0.1.2 (night W1): our lamps at night
            if (_extrasChanged) Extras(m, v, at);
            // Build 5 (buildings-wire W4): a roof made as its own piece (the bunker's) is on from afar and off near the camera, where the men show at their ports (interface.json bunker.roofFrom).
            if (_roofOf[v.Kind] is { Model: not null } roof && Vector3.Distance(eye, at + Vector3.UnitY * (v.Kind < _infoOf.Length && _infoOf[v.Kind] is { } bi ? bi.Height : m.Max.Y)) >= roofFrom) { Add(roof, _kindItem with { Light = new Vector4(0, 0, size, 0), Cut = new Vector4(0, 0, 0, _kindItem.Cut.W) }); /* v0.1.3 review: the roof keeps whose it is (no night light on theirs) */ roofs = roofs * 31 + v.Id + 1; }
        }
        CarriedStretchers(c); /* v0.3.9 (v039-medics): Crowd/StretcherDraw.cs */ CarriedCrates(c); // v0.1.2 (crates W2): the crates in their carriers' hands (Crowd/CrateDraw.cs)
        PiecesSettle(piecesHash); // v0.1.2 (cutaway W3): eggs, flags and hearts redraw their kept shadows only when they change
        if (roofs != _roofs) { _roofs = roofs; foreach (var r in _roofOf) if (r is not null) r.StillChanged = true; }
        // v0.1.1 (bugwire W4): the vents' glow pieces; the kept shadows are redrawn only when they change (they come and go with the night and the works).
        var glowHash = _glowItems.Count; foreach (var g in _glowItems) { Add(_glow, g); glowHash = glowHash * 31 + (int)(g.Place.X * 8) * 7 + (int)(g.Place.Z * 8) + (int)(g.Light.X * 64) * 3; }
        if (glowHash != _glowHash) { _glowHash = glowHash; _glow.StillChanged = true; }
        foreach (var (k, item) in _extras) Add(k, item);
        if (_extrasChanged) { if (_scaffold is not null) _scaffold.StillChanged = true; if (_rubble is not null) _rubble.StillChanged = true; _extrasChanged = false; }
        StripsSettle(); // v0.3.10 (v0310-picture)
        foreach (var k in _kinds) { _pass.Set(k.Index, k.Items.AsSpan(0, k.Count), k.StillChanged); k.StillChanged = false; }
        if (_ghosts is not null) DrawGhosts(c);
    }

    /// <summary>Build 5 (item 9): the ghosts of the ordered (worked out each half second of the rules) and of the hand (each frame), into the ghost pass's batch.</summary>
    private void DrawGhosts(LiveContext c)
    {
        var batch = _ghosts!.Batch; batch.Clear(); var look = InterfaceData.Now.Ghost; var queued = GhostLook.Of(look.Queued); var waiting = GhostLook.Of(look.Waiting);
        if (c.Sim.Tick - _queuedAt >= 10 || c.Sim.Tick < _queuedAt) Queue(c); StripGhosts(c, batch, queued); /* v0.3.10 (v0310-picture) */
        foreach (var (lot, _, built, seed, wait) in _queued) batch.AddLot(lot, c.OriginX, c.OriginZ, wait ? waiting : queued, built, seed);
        foreach (var q in _queuedModels) Model(c, q.Kind, q.X, q.Z, q.Yaw, q.Waiting ? waiting : queued, q.Built, q.Seed);
        // What the hand holds (WarBar writes it): green where it may go, red where not, amber where it would wait for goods.
        var good = GhostLook.Of(look.Good); var refused = GhostLook.Of(look.Refused); StripGhost.Draw(batch, c.OriginX, c.OriginZ, good, refused, waiting); // v0.3.10 (v0310-hand): the airstrip in hand, on its finished ground
        for (var i = 0; i < GhostHand.Count; i++)
        {
            ref readonly var h = ref GhostHand.Items[i]; if ((uint)h.Kind >= (uint)_buildings.Length || _buildings[h.Kind].Side == Side.Bugs && _buildings[h.Kind].Does != Purpose.Ridge) continue; /* v0.3.4 (v034-walls): the bug player's Ridge in hand */ var k = _buildings[h.Kind]; var tint = h.State switch { GhostHand.Look.Refused => refused, GhostHand.Look.Waiting => waiting, _ => good };
            if (k.Does.IsLine()) { LineDraw.Ghost(k.Does, k.Height, k.HalfWide, new Vector2(h.X, h.Z), new Vector2(h.ToX, h.ToZ), k.Does == Purpose.Wall ? WallHome(new Vector2(h.X, h.Z), new Vector2(h.ToX, h.ToZ)) : GhostHand.Base /* v0.3.4 (v034-walls): the inside as the rules decide it */, _ground, _lineLook, _hand, Depth); batch.AddLot(_hand, c.OriginX, c.OriginZ, tint, 0, 0); continue; }
            var sim = _simOf[h.Kind]; if (WarYard.DrawsBoxes(k)) { _shaper.Shape(c.Sim, Whole(-1, sim, h.X, h.Z, h.Yaw), k, _hand, Radius(c, sim)); batch.AddLot(_hand, c.OriginX, c.OriginZ, tint, 0, 0); }
            Model(c, sim, h.X, h.Z, h.Yaw, tint, 0, 0);
        }
    }

    /// <summary>A building as it will stand, whole. id: the ordered place's own number, so WarYard rolls the same details it will build (-1: in hand).</summary>
    private static PlaceView Whole(int id, int simKind, double x, double z, float yaw) => new() { Id = id, Kind = (ushort)Math.Max(0, simKind), Side = Side.Humans, X = x, Z = z, Yaw = yaw, Built = 1, Health = 1 };
    private static float Radius(LiveContext c, int simKind) => (uint)simKind < (uint)c.Sim.Kinds.Count ? c.Sim.Kinds[simKind].Radius : 1.5f;

    /// <summary>A place model's ghost, when the kind has a model (its own, or the stand-in names.json gives it).</summary>
    private void Model(LiveContext c, int simKind, double x, double z, float yaw, Vector4 tint, float built, float seed)
    {
        if ((uint)simKind >= (uint)_ofSim.Count || _ofSim[simKind] is not { Model: { } m } k) return; if (k.Ghost < 0) k.Ghost = _ghosts!.Add(m);
        var size = simKind < _sizes.Count ? _sizes[simKind] : 1; _ghosts!.Batch.Add(k.Ghost, new GhostModelItem { Place = new Vector4((float)(x - c.OriginX), c.Sim.Ground(x, z), (float)(z - c.OriginZ), yaw), Tint = tint, Info = new Vector4(built, m.Grown ? -m.Max.Y : m.Max.Y, seed, size) }); // v0.1.1 (bugwire W2): a negative height tells ghost.frag it is grown
    }

    /// <summary>Ours ordered and not yet built (or waiting for goods): their boxes or models, and lines' stretches not yet dug. Where our base is, for the spoil.</summary>
    private void Queue(LiveContext c)
    {
        _queuedAt = c.Sim.Tick; _queued.Clear(); _queuedModels.Clear(); _spareUsed = 0; if (c.Sim is Dirtside.Sim.Battle.IChanging { Data: { } data }) _lineLook = new LineDraw.LineLook(data.Plough.Spoil is { Length: >= 3 } sp ? sp[0] : 2.4f, data.Plough.Spoil is { Length: >= 3 } sp2 ? sp2[1] : 1.2f, data.Plough.Spoil is { Length: >= 3 } sp3 ? sp3[2] : 0.45f, data.Walls.DitchAt, data.Walls.StepAt, data.Walls.Step, data.Walls.Half, data.Walls.Height, data.Ridge.Half, data.Ridge.Height); // v0.3.4 (v034-walls): a wall's and a Ridge's ghost
        var mine = BugUi.Playing(c.Sim) ? Side.Bugs : Side.Humans; // v0.3.7 (v037-materials, F06): the side the person plays; the other side's plans are its own (Spectate: nobody plays, the humans' as before)
        for (var i = 0; i < _count; i++)
        {
            ref var v = ref _view[i]; if (v.Kind >= _infoOf.Length || _infoOf[v.Kind] is not { } k || v.Side != Side.Humans) continue;
            if (k.Does == Purpose.Headquarters) { GhostHand.Base = new Vector2((float)v.X, (float)v.Z); continue; }
            if (!Ghosted(v, k, mine)) continue; var seed = _held[i].Seed;
            if (WarYard.DrawsBoxes(k)) { var lot = Spare(); _shaper.Shape(c.Sim, Whole(v.Id, v.Kind, v.X, v.Z, v.Yaw), k, lot, Radius(c, v.Kind)); _queued.Add((lot, v.Id, v.Built, seed, v.Waiting)); }
            if (v.Kind < _ofSim.Count && _ofSim[v.Kind] is { Model: not null }) _queuedModels.Add((v.Id, v.Kind, (float)v.X, (float)v.Z, v.Yaw, v.Built, seed, v.Waiting));
        }
        // v0.3.3 (v033-ages): a section's landing spot, kept while its step is researched and while it falls: its ghost, amber (waiting). No ring, no ping. Our side only (the bugs see Age 0).
        if (_war is { } aw && aw.Ages is { Stage: 1 or 2, Age: > 0 } ag && (uint)ag.Kind < (uint)_simOf.Length && _simOf[ag.Kind] >= 0) _queuedModels.Add((-1, _simOf[ag.Kind], ag.X, ag.Z, ag.Yaw, 0, 0, true));
        // Lines ordered and not finished: each stretch not yet dug or built, as its ghost (Build 5 item 6: stretches go in any order).
        if (_war is null) return; var n = _war.CopyBuildings(_all); var step = 10f; var least = 6f; var fox = 2f; if (c.Sim is Dirtside.Sim.Battle.IChanging { Data: { } d2 }) { step = MathF.Max(1, d2.Builders.LineStep); least = d2.Builders.StretchLeast; fox = MathF.Max(0.5f, d2.DigIn.Foxhole); }
        for (var i = 0; i < n; i++)
        {
            ref var b = ref _all[i]; if (b.Long <= 0 || b.Built >= 1 || b.Ruin || b.Side != Side.Humans || mine != Side.Humans || (uint)b.Kind >= (uint)_buildings.Length) continue; var k = _buildings[b.Kind]; if (!k.Does.IsLine() || k.Does == Purpose.Airstrip && _sWhole[0] is { Model: not null } /* v0.3.10 (v0310-picture): piece by piece, StripGhosts; its outline is StripTool.Marks. Without the pieces' models this ghost stays, so what is ordered always shows */) continue;
            if (k.Does == Purpose.Trench && b.Built > 0 && b.Long <= fox + 0.01f) continue; // v0.1.8 (round 2, item 10): a foxhole being dug shows as its own hole going down (BattleSim Deepen); its ghost stood beside it, outlined
            var dir = new Vector2(MathF.Sin(b.Yaw), MathF.Cos(b.Yaw)); var a = new Vector2(b.X, b.Z) - dir * (b.Long / 2); var stretches = Dirtside.Sim.Battle.LineStretches.Count(b.Long, step, least);
            if (stretches <= 0) { Uncut(k, b, a, dir, 0, b.Long); continue; }
            for (var s = 0; s < stretches && s < 64; s++)
            {
                if ((b.Dug >> s & 1) != 0) continue; var (s0, s1) = Dirtside.Sim.Battle.LineStretches.Span(b.Long, step, least, s); Uncut(k, b, a, dir, s0, s1);
            }
        }
    }
    /// <summary>v0.1.4 (note 8): the ghost of metres t0..t1 of line b, only where its earth is not cut yet: a trench is dug 2 m at a time behind the men, so the dark cut is
    /// never painted over ground that is still whole nor over a trench already dug. Banks and other lines: the whole stretch. Runs of uncut ground each get their own ghost.</summary>
    private void Uncut(in BuildingInfo k, in BuildingNow b, Vector2 a, Vector2 dir, float t0, float t1)
    {
        if (k.Does != Purpose.Trench || _earth is null) { Ghost(k, b, a + dir * t0, a + dir * t1); return; }
        Span<(float From, float To)> runs = stackalloc (float, float)[LineDraw.MostRuns]; var n = LineDraw.Uncut(_earth, a, dir, t0, t1, runs);
        for (var i = 0; i < n; i++) Ghost(k, b, a + dir * runs[i].From, a + dir * runs[i].To);
    }
    private void Ghost(in BuildingInfo k, in BuildingNow b, Vector2 p, Vector2 q) { var lot = Spare(); LineDraw.Ghost(k.Does, k.Height, k.HalfWide, p, q, k.Does == Purpose.Wall ? WallHome(p, q) : GhostHand.Base /* v0.3.4 (v034-walls) */, _ground, _lineLook, lot, Depth); _queued.Add((lot, b.Number, 0, 0, b.Waiting)); }

    /// <summary>v0.1.1 (bugwire): whether an ordered place gets a ghost. Ours only, and only while not begun or waiting for goods; not fallen; not a line; not the headquarters.
    /// Bug works never: nobody orders them, they grow (the place pass draws them from the frame up). v0.3.7 (v037-materials, F06): only for the person who plays the humans
    /// (mine): playing the bugs, the human computer's or the far player's plans are not shown; a site it has begun still stands as itself (the place pass).</summary>
    public static bool Ghosted(in PlaceView v, in BuildingInfo k, Side mine) =>
        v.Side == Side.Humans && mine == Side.Humans && k.Side != Side.Bugs && k.Does != Purpose.Headquarters && !(v.Built >= 1 && !v.Waiting) && !(v.Health <= 0.001f && v.Built >= 1) && !k.Does.IsLine();
    private BoxLot Spare() { if (_spareUsed == _spare.Count) _spare.Add(new BoxLot()); return _spare[_spareUsed++]; }

    private PlaceInstance _kindItem; private int _roofs;

    /// <summary>Build 5 (buildings-wire W4, owner answer 7): a fallen building. Its own hand-made ruin (&lt;kind&gt;_ruin.place) crumbling from the top and sinking as it fades over
    /// war.json ruins.fade; without one, its own model broken by the shader (health 0) over the shared rubble (Extras), sinking. Gone at the end; the rules then free its place.
    /// No light, no smoke, no goods: a ruin is dead. Not cover and no influence: that is the rules' (BattleSim.War.cs Wreck).</summary>
    private void Ruin(LiveContext c, KindDraw k, PlaceModel m, in Held h, in PlaceView v)
    {
        if (v.Closed == HoleClosed.Filled && v.Kind < _filledOf.Count && _filledOf[v.Kind] is { Model: { } fm } shut) { Filled(c, shut, fm, h, v); return; } // owed-rules: our Engineers filled it
        var own = v.Charred && v.Kind == _hangarKind && _hBurnt is { Model: not null } /* v0.3.10 (v0310-picture): a hangar that fell burning */ ? _hBurnt : (v.Id & 1) == 1 && v.Kind < _twoRuinOf.Count && _twoRuinOf[v.Kind] is { Model: not null } tr ? tr : v.Kind < _ruinOf.Count ? _ruinOf[v.Kind] : null; var draw = own?.Model is not null ? own : k; /* v0.1.2 (warrenart): a second Warren's own ruin */ var look = PlaceFiles.Ruin(v.RuinAge, own?.Model is not null, draw.Model!.Max.Y); if (look.Gone) return; if (draw == _hBurnt && _hBurnt is not null) draw.Shape = Dice.Mix(draw.Shape ^ (uint)v.Id ^ (ulong)(look.Health * 128) << 32); /* v0.3.10: its kept shadow sinks with it, in the same 64 steps as every ruin's (OnTick): its sinking goes with its crumbling */
        var size = v.Kind < _sizes.Count ? _sizes[v.Kind] : 1; var at = new Vector3((float)(v.X - c.OriginX), h.Y - look.Sink, (float)(v.Z - c.OriginZ));
        if (draw.Model.Grown || m.Grown) { Add(draw, GrownLook.Fallen(at, v.Yaw, v.RuinAge, own?.Model is not null, h.Seed, size)); return; } // v0.1.1 (bugwire W1): a bug work's ruin loses its growth in reverse, no rubble
        Add(draw, new PlaceInstance { Place = new Vector4(at, v.Yaw), State = new Vector4(1, look.Health, 0, 0), Move = new Vector4(0, 0, h.Seed, 0), Tint = new Vector4(0.9f, 0.8f, 0.7f, 0), Light = new Vector4(0, 0, size, 0), Cut = new Vector4(0, 0, 0, v.Side == Side.Humans ? v.Charred ? 2 : 0 : 1) }); // v0.3.5 (v035-siege, C13): cut.w 2, ours fallen burning: charred (place.frag)
        if (_extrasChanged) Extras(m, v, new Vector3(at.X, h.Y, at.Z));
    }

    /// <summary>v0.1.1 (owed-rules): a bug hole our Engineers shovelled shut: the art's filled hole (tamped earth, spade marks), whole, sinking away as the ruin fades
    /// (war.json ruins.fade). Not the blown-in ruin, which is for explosives.</summary>
    private void Filled(LiveContext c, KindDraw shut, PlaceModel fm, in Held h, in PlaceView v)
    {
        var look = PlaceFiles.Ruin(v.RuinAge, true, fm.Max.Y); if (look.Gone) return; var size = v.Kind < _sizes.Count ? _sizes[v.Kind] : 1; var at = new Vector3((float)(v.X - c.OriginX), h.Y - look.Sink, (float)(v.Z - c.OriginZ));
        Add(shut, fm.Grown ? GrownLook.Standing(at, v.Yaw, 1, 1, h.Seed, size, 0) : new PlaceInstance { Place = new Vector4(at, v.Yaw), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, h.Seed, 0), Tint = new Vector4(0.9f, 0.8f, 0.7f, 0), Light = new Vector4(0, 0, size, 0), Cut = new Vector4(0, 0, 0, v.Side == Side.Humans ? 0 : 1) }); // v0.1.3 review: a filled bug hole gets no night light for our side
    }

    private static void Add(KindDraw k, in PlaceInstance item) { if (k.Count == k.Items.Length) Array.Resize(ref k.Items, k.Count * 2); k.Items[k.Count++] = item; }
    private void Ask(Vector3 at, float radius, float strength, float seed, float soot, int place) { _asks.Add(new SmokeAsk(at, radius, strength, soot, place)); _smoke.Add(at, radius, strength, seed, soot); }

    /// <summary>v0.1.1 (bugwire W1, W4): a grown bug work, standing or growing: drawn by growth order, its vents breathing pale mist and, at night, a faint glow.</summary>
    private void GrownWork(LiveContext c, KindDraw k, PlaceModel m, ref Held h, in PlaceView v, Vector3 eye, float night, GrownLook.Look look, Vector4 cut)
    {
        var size = v.Kind < _sizes.Count ? _sizes[v.Kind] : 1; var at = new Vector3((float)(v.X - c.OriginX), h.Y, (float)(v.Z - c.OriginZ));
        // review: its parts move at its idle rate, as ours do (the phase the tick keeps; it was left at 0, so a grown work's moving parts stood still)
        var phase = float.Lerp(h.OldPhase, h.Phase, c.Between); if (c.Time == c.PreviousTime) h.DrawnPhase = phase;
        var item = GrownLook.Standing(at, v.Yaw, GrownLook.Drawn(h.Grow), v.Health, h.Seed, size, k.Idle, phase, h.DrawnPhase); item.Cut = cut; Add(k, item); h.DrawnPhase = phase;
        if (v.Built < 1 || v.Health <= 0.02f || cut.Z > 0.5f) return; /* v0.1.2 (cutaway W3): cut away, its crown and vents are gone */ var from = _asks.Count; GrownLook.Vents(m, at, v.Yaw, size, k.Idle, eye, night, look, h.Seed, v.Id, _asks, _glowItems);
        for (var i = from; i < _asks.Count; i++) _smoke.Add(_asks[i].At, _asks[i].Radius, _asks[i].Strength, h.Seed + (i - from) * 0.31f, _asks[i].Soot);
    }

    /// <summary>Scaffolding round what is being built, as high as the work is; rubble at the foot of what is falling down. v0.1.1 (bugwire W1): none round a bug work (grown, never gothic).</summary>
    private void Extras(PlaceModel m, in PlaceView v, Vector3 at)
    {
        if (v.Side == Side.Bugs || m.Grown) return;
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
        var fallen = v.Health <= 0.001f && v.Built >= 1; if (fallen && v.Kind < _ruinOf.Count && _ruinOf[v.Kind] is not null) return; // its own ruin is its rubble
        if (v.Health < 0.4f && v.Built >= 1 && (m.Max.Y > 4 || fallen) && _rubble?.Model is { } rm)
        {
            var sink = fallen ? PlaceFiles.Ruin(v.RuinAge, false, rm.Max.Y).Sink : 0; // Build 5 (buildings-wire W4): the shared rubble under a fallen model sinks as the ruin fades
            var n = Math.Max(1, (int)((m.Max.X - m.Min.X) / 5f)); for (var i = 0; i < n; i++) { var p = World(new Vector3((i - (n - 1) / 2f) * 4.6f, -sink, m.Max.Z * 0.6f)); _extras.Add((_rubble, new PlaceInstance { Place = new Vector4(p, v.Yaw + i * 1.9f + v.Id), State = new Vector4(1, 1, 0, 1), Move = new Vector4(0, 0, 0.5f, 0), Tint = new Vector4(0.62f, 0.54f, 0.45f, 0), Light = new Vector4(0, 0, 1, 0) })); }
        }
    }

    private static Vector3 LookOf(Cargo holds, IReadOnlyList<string> items)
    {
        if (!holds.Any || holds.Item >= items.Count) return new Vector3(0.9f, 0.8f, 0.7f);
        var name = items[holds.Item]; foreach (var (word, colour) in Looks) if (name.Contains(word, StringComparison.OrdinalIgnoreCase)) return colour;
        return new Vector3(0.9f, 0.8f, 0.7f);
    }

    private const byte LightFire = 0, LightLamp = 1, LightHead = 2, LightSpot = 3; // v0.1.2 (defences W3): a spotlight's pool
    private int _slots = 2; private bool[] _vehicle = []; private int _vehicleKinds = -1;

    /// <summary>The strongest lights near what the camera looks at light what is round them: two fires at most, and at night our lamps and the vehicles' headlamps, up to
    /// look.day.lampSlots of the point lights in all (v0.1.2, night W1: the rest are the battle's). All other light is in the models.</summary>
    public void AddLights(float time, ref FrameConstants constants)
    {
        var eye = new Vector3(constants.Camera.X, constants.Camera.Y, constants.Camera.Z); var fires = 0; var spots = 0; var flares = 0;
        for (var n = 0; n < _slots + _spotSlots + _flareSlots && _lights.Count > 0; n++)
        {
            var best = -1; for (var i = 0; i < _lights.Count; i++) if (_lights[i].Kind == LightSpot && spots < _spotSlots && (best < 0 || Score(_lights[i]) > Score(_lights[best]))) best = i; // v0.1.2 (defences W3): spotlights' pools first, light.slots of them
            if (best < 0) for (var i = 0; i < _lights.Count; i++) if (_lights[i].Kind == LightFlare && flares < _flareSlots && (best < 0 || Score(_lights[i]) > Score(_lights[best]))) best = i; // v0.3.2 (v032-field): then flares, flares.slots of them (FieldDraw.cs)
            if (best >= 0) { if (_lights[best].Kind == LightSpot) spots++; else flares++; } else if (n >= _slots + spots + flares) return; else for (var i = 0; i < _lights.Count; i++) if (_lights[i].Kind is not (LightSpot or LightFlare) && (_lights[i].Kind != LightFire || fires < 2) && (best < 0 || Score(_lights[i]) > Score(_lights[best]))) best = i;
            if (best < 0) return; var l = _lights[best]; _lights.RemoveAt(best); var slot = (int)constants.Jitter.W; if (slot >= FrameLighting.MaxPointLights || l.Strength < 0.1f) return;
            var flicker = l.Kind == LightHead ? 1f : 0.88f + 0.12f * MathF.Sin(time * 11f + best) * MathF.Sin(time * 7.3f); if (l.Kind == LightFire) fires++;
            var colour = l.Kind switch { LightFire => new Vector3(1f, 0.36f, 0.08f) * 26f, LightLamp => new Vector3(1f, 0.52f, 0.17f) * 14f, LightSpot => SpotColour * 40f, LightFlare => FlareLight(LightFlare, 1) * (1 + l.Radius * l.Radius / 1.3225f) / 100f, _ => new Vector3(1f, 0.9f, 0.74f) * 30f }; // v0.3.2 (v032-field): a flare lights the edge of its circle at flares.glow / 100, more under it
            if (l.Kind == LightFlare) flicker = 0.93f + 0.07f * MathF.Sin(time * 17f + best * 3) * MathF.Sin(time * 5.3f); // a burning star: a quick, shallow flutter
            constants.PointLights[slot * 2] = new Vector4(l.At, l.Radius * (l.Kind is LightHead or LightFlare ? 1 : 2.4f)); constants.PointLights[slot * 2 + 1] = new Vector4(colour * l.Strength * flicker, l.Kind == LightSpot ? 1 - _spotInSmoke : 0); constants.Jitter.W = slot + 1; // w: the share kept off smoke (fog_inject.comp)
        }
        float Score((Vector3 At, float Strength, float Radius, byte Kind) l) => l.Strength / (1 + Vector3.DistanceSquared(l.At, eye));
    }

    /// <summary>v0.1.2 (night W1, B4 2): our vehicles' two headlamps at night, each a pool of light a few metres ahead of its lamp. Ours only, alive, not tunnelling.</summary>
    private void Headlamps(LiveContext c, float lit)
    {
        var kinds = c.Sim.Kinds; if (_vehicleKinds != kinds.Count) { _vehicleKinds = kinds.Count; _vehicle = new bool[kinds.Count]; for (var i = 0; i < kinds.Count; i++) _vehicle[i] = !kinds[i].IsPlace && IsVehicle(kinds[i].Name); }
        foreach (ref readonly var b in c.Sim.Bodies)
        {
            if (b.Kind >= _vehicle.Length || !_vehicle[b.Kind] || b.Side != Side.Humans || b.Act == Act.Dead || b.Health <= 0) continue;
            var k = kinds[b.Kind]; var (s, co) = MathF.SinCos(b.Yaw); var ahead = new Vector3(s, 0, co); var side = new Vector3(co, 0, -s); var y = c.Sim.Ground(b.X, b.Z) + b.Lift + MathF.Min(1.2f, k.Height * 0.45f);
            if (Crowd.CrowdPart.Current is { } crowd && crowd.HullOf(b.Id, out var hullAt, out var hullTurn, out var drawn) && drawn is { Lamps.Length: 2 } lamps)
            { // v0.1.2 (vehiclelook): the lamps on the sprung hull: they dip, rise and lean with it, and so do their pools
                var nose = Vector3.Transform(Vector3.UnitX, hullTurn); foreach (var lamp in lamps.Lamps) _lights.Add((hullAt + Vector3.Transform(lamp, hullTurn) + nose * 3f, lit, 18f, LightHead)); continue;
            }
            var front = new Vector3((float)(b.X - c.OriginX), y, (float)(b.Z - c.OriginZ)) + ahead * (k.Radius * 0.9f + 3f);
            for (var l = -1; l <= 1; l += 2) _lights.Add((front + side * (l * MathF.Min(0.8f, k.Radius * 0.3f)), lit, 18f, LightHead));
        }
    }
    /// <summary>The bodies that drive: the transport (and the Sower on its chassis), the Construction Vehicle, the howitzer tank and the Ox.</summary>
    public static bool IsVehicle(string kind) => kind is "truck" or "plough" or "howitzer_tank" or "battle_tank" or "thatch" /* v0.3.4 (v034-thatch) */;

    public void Dispose() { if (Current == this) Current = null; CutAway.Table = CutTable.Empty; _ghosts?.Dispose(); _beams?.Dispose(); _smoke.Dispose(); _pass.Dispose(); }
}

/// <summary>Build 5 (buildings-wire W4): which file draws a kind, its ruin and roof, and how a ruin looks as it fades. Plain rules, no graphics card: the checks (PlaceTests) call them.</summary>
public static class PlaceFiles
{
    /// <summary>The file a kind is drawn with: its own (&lt;kind&gt;.place) first, then its names.json stand-in, then the old prefixed names ("drill" is machine_drill). Null: none.</summary>
    public static string? Choose(string kind, string? stand, Func<string, bool> exists)
    {
        if (exists(kind)) return kind; if (stand is not null && exists(stand)) return stand;
        foreach (var pre in Prefixes) if (exists(pre + kind)) return pre + kind; return null;
    }
    private static readonly string[] Prefixes = ["machine_", "bastion_", "store_", "trench_"];
    /// <summary>The kind's own hand-made ruin, when it is drawn with its own model and &lt;kind&gt;_ruin.place exists. A stand-in's kind has none (its ruin is the shader's).</summary>
    public static string? RuinOf(string kind, string? chosen, Func<string, bool> exists) => chosen == kind && exists(kind + "_ruin") ? kind + "_ruin" : null;
    /// <summary>v0.1.2 (warrenart): the kind's second model (a Warren is one of two of its size, chosen by its number as the rules choose its rooms: RoomFile.FileOf), when it is drawn
    /// with its own model and the second exists; else null.</summary>
    public static string? SecondOf(string kind, string? chosen, Func<string, bool> exists) => chosen == kind && Dirtside.Sim.Battle.RoomFile.FileOf(kind, 1) is var two && two != kind && exists(two) ? two : null;
    /// <summary>v0.1.1 (owed-rules): the kind's shovelled-shut model (bug_hole_filled.place), when it is drawn with its own model and &lt;kind&gt;_filled.place exists.</summary>
    public static string? FilledOf(string kind, string? chosen, Func<string, bool> exists) => chosen == kind && exists(kind + "_filled") ? kind + "_filled" : null;
    /// <summary>A roof made as a piece of its own (bunker_roof.place), lifted off near the camera.</summary>
    public static string? RoofOf(string kind, string? chosen, Func<string, bool> exists) => chosen == kind && exists(kind + "_roof") ? kind + "_roof" : null;

    /// <summary>How a ruin is drawn: the health the shader breaks it to, how far it has sunk into the ground (metres), and whether it is gone.</summary>
    public readonly record struct RuinLook(float Health, float Sink, bool Gone);
    /// <param name="age">PlaceView.RuinAge: 0 just fallen .. 1 gone.</param>
    /// <param name="own">It has its own ruin model: whole when it falls, crumbling from the top as it fades. Otherwise the building's own model, broken (health 0) from the start.</param>
    /// <param name="height">The drawn model's height: at the end its top is under the ground.</param>
    public static RuinLook Ruin(float age, bool own, float height)
    {
        age = float.IsFinite(age) ? Math.Clamp(age, 0, 1) : 1; return new(own ? 0.5f * (1 - age) : 0, age * (MathF.Max(0, height) + 0.5f), age >= 1);
    }
}

/// <summary>
/// v0.1.1 (bugwire W1, W4; the owner's answers 3 and 9): how a grown bug work is drawn. Its growth eases between the rules' twentieths (View sends Built in steps so
/// shadows are not redrawn each tick), only while the rules say it is being built: it never runs ahead of them, so it stops when the builders stop and at finished.
/// Its instance is marked grown (Light.W 1: the shaders show it by growth order). Its vents breathe pale mist (soot 0) whenever it stands, busy or not (the fog keeps
/// theirs at Busy 0), near the camera; at night a faint slow glow sits in each vent, pale amber. Numbers: data/interface.json "bugWorks".
/// Plain rules, no graphics card: <see cref="PlacesPart"/> draws with them and the checks (V011BugWireTests) call them. Nothing here allocates.
/// </summary>
public static class GrownLook
{
    /// <summary>Light.W of a place instance: ours (the old look), a grown bug work, the glow in a vent.</summary>
    public const float Ours = 0, Grown = 1, Glow = 2;
    /// <summary>Drawn growth moves in steps this fine (a two-hundredth), so the kept shadows are redrawn a few times a second while something grows, not every frame.</summary>
    public const int Fine = 200;
    /// <summary>Ticks a twentieth is first taken to need, before the rules' own pace is seen (3 s: a 60 s work).</summary>
    public const float FirstStepTicks = 60;

    /// <param name="Mist">How thick the vents' pale mist is.</param><param name="MistNear">Camera metres past which no mist is drawn.</param>
    /// <param name="GlowStrength">The night glow's strength.</param><param name="BreathsPerMinute">How slowly it breathes.</param>
    /// <param name="DarkAt">Sun height (degrees) at or below which it is fully night.</param><param name="LightAt">Sun height at or above which there is no glow.</param>
    public sealed record Look(float Mist = 0.45f, float MistNear = 320, float GlowStrength = 0.6f, float BreathsPerMinute = 7, float DarkAt = 3, float LightAt = 12);

    /// <summary>The one copy, read from data/interface.json at first use (a missing file or key keeps the numbers above).</summary>
    public static Look Now => Loaded.Value;
    private static readonly Lazy<Look> Loaded = new(() =>
    {
        try
        {
            var path = ""; for (var d = new DirectoryInfo(Dirtside.Assets.AssetFolder.Find()); d is not null && !File.Exists(path); d = d.Parent) path = Path.Combine(d.FullName, "data", "interface.json");
            return File.Exists(path) ? Read(File.ReadAllText(path)) : new Look();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Dirtside.Assets.AssetException) { return new Look(); }
    });

    /// <summary>The "bugWorks" part of an interface.json's text; the numbers above where it says nothing or can't be read.</summary>
    public static Look Read(string text)
    {
        var l = new Look();
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            if (!doc.RootElement.TryGetProperty("bugWorks"u8, out var b) || b.ValueKind != JsonValueKind.Object) return l;
            float One(string key, float was, float least, float most) => b.TryGetProperty(key, out var e) && e.ValueKind == JsonValueKind.Number && float.IsFinite(e.GetSingle()) ? Math.Clamp(e.GetSingle(), least, most) : was;
            float Two(string key, int i, float was, float least, float most) => b.TryGetProperty(key, out var e) && e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > i && e[i].ValueKind == JsonValueKind.Number && float.IsFinite(e[i].GetSingle()) ? Math.Clamp(e[i].GetSingle(), least, most) : was;
            l = new Look(One("mist", l.Mist, 0, 4), One("mistNear", l.MistNear, 0, 5000), Two("ventGlow", 0, l.GlowStrength, 0, 10), Two("ventGlow", 1, l.BreathsPerMinute, 0, 120), Two("night", 0, l.DarkAt, -90, 90), Two("night", 1, l.LightAt, -90, 90));
            return l.LightAt <= l.DarkAt ? l with { LightAt = l.DarkAt + 0.01f } : l;
        }
        catch (JsonException) { return l; }
    }

    /// <summary>One work's growth as drawn. Shown never passes Seen (what the rules last said); PerTick is the pace the rules were seen to go.</summary>
    public struct Growth { public float Shown, Seen, PerTick; public int Ticks; public bool Started; }

    /// <summary>Once a picture tick, with the rules' Built (in twentieths) and the rules ticks it covers (v0.3.3, v033-perf 4a: a 2x/4x batch). True when the drawn growth (<see cref="Drawn"/>) changed.</summary>
    public static bool Step(ref Growth g, float built, int ticks = 1)
    {
        built = float.IsFinite(built) ? Math.Clamp(built, 0, 1) : 1; var was = Drawn(g);
        if (!g.Started) { g = new Growth { Shown = built, Seen = built, PerTick = 0.05f / FirstStepTicks, Started = true }; return true; } // first seen: as it is, no easing from nothing
        ticks = Math.Clamp(ticks, 1, 64); g.Ticks += ticks;
        if (built != g.Seen)
        {
            if (built > g.Seen) g.PerTick = Math.Clamp((built - g.Seen) / g.Ticks, 0.05f / 2400, 0.05f); // the pace it was seen to go, from one step to the next
            if (built < g.Seen || built - g.Shown > 0.1f) g.Shown = MathF.Max(0, built - 0.05f); // went back, or jumped (a save, a lost step): one step behind, no long chase
            g.Seen = built; g.Ticks = 0;
        }
        g.Shown = MathF.Min(g.Seen, g.Shown + g.PerTick * ticks); // grows only while the rules say it is being built: never past them, so it stops when they stop
        return Drawn(g) != was;
    }

    /// <summary>The growth the instance is drawn with: whole at 1, else in steps of <see cref="Fine"/>.</summary>
    public static float Drawn(in Growth g) => g.Shown >= 1 ? 1 : MathF.Floor(g.Shown * Fine) / Fine;

    /// <summary>How dark it is for the vents, 0 day .. 1 night, from the SUN's height in degrees (v0.1.2, night W1, B4 critic 1: DayClock's sun height, never the light's direction,
    /// which at night is the moon's).</summary>
    public static float Night(float sunHeight, Look look)
    {
        if (!float.IsFinite(sunHeight)) return 0; var t = Math.Clamp((sunHeight - look.DarkAt) / MathF.Max(0.01f, look.LightAt - look.DarkAt), 0, 1); return 1 - t * t * (3 - 2 * t);
    }
    /// <summary>The height (degrees) of a direction toward the sun: for a picture with no day (the battle behind the menu), whose light is always the sun.</summary>
    public static float HeightOf(Vector3 towardSun)
    {
        var l = towardSun.Length(); if (!(l > 1e-6f) || !float.IsFinite(l)) return 90; return MathF.Asin(Math.Clamp(towardSun.Y / l, -1, 1)) * (180 / MathF.PI);
    }

    /// <summary>A standing (or growing) grown work. State.Z: its idle rate (theirs are never busy in the picture); Move.XY: its parts' phase now and as last drawn.</summary>
    public static PlaceInstance Standing(Vector3 at, float yaw, float built, float health, float seed, float size, float idle, float phase = 0, float before = 0) =>
        new() { Place = new Vector4(at, yaw), State = new Vector4(built, Math.Clamp(health, 0, 1), idle, 0), Move = new Vector4(phase, before, seed, 0), Tint = new Vector4(0.9f, 0.8f, 0.7f, 0), Light = new Vector4(0, 0, size, Grown) };

    /// <summary>A fallen grown work, <paramref name="age"/> 0 just fallen .. 1 gone (PlaceView.RuinAge). Its own ruin model starts whole and loses its growth in reverse as it fades;
    /// without one, its standing model is drawn stripped toward its frame. It sinks as <see cref="PlaceFiles.Ruin"/> says.</summary>
    public static PlaceInstance Fallen(Vector3 at, float yaw, float age, bool own, float seed, float size)
    {
        age = float.IsFinite(age) ? Math.Clamp(age, 0, 1) : 1; var health = own ? 1 - age : 0.5f * (1 - age);
        return new() { Place = new Vector4(at, yaw), State = new Vector4(1, health, 0, 0), Move = new Vector4(0, 0, seed, 0), Tint = new Vector4(0.9f, 0.8f, 0.7f, 0), Light = new Vector4(0, 0, size, Grown) };
    }

    /// <summary>The vents (the model's smokes) of a work that stands finished: pale mist (soot 0) near the camera, busy or not, at least its idle rate; at night a glow piece
    /// in each (a sphere 0.8 of the vent across, set 0.9 of it down, as the renders show it). Both lists are kept by the caller and only appended to.</summary>
    public static void Vents(PlaceModel m, Vector3 at, float yaw, float size, float idle, Vector3 eye, float night, Look look, float seed, int id, List<PlacesPart.SmokeAsk> mist, List<PlaceInstance> glow)
    {
        var (s, co) = MathF.SinCos(yaw); var near = look.MistNear * look.MistNear; var thick = MathF.Max(look.Mist, idle); var lit = look.GlowStrength * night;
        for (var j = 0; j < m.Smokes.Count; j++)
        {
            var q = m.Smokes[j]; var p = q.At * size; var w = at + new Vector3(p.X * co + p.Z * s, p.Y, -p.X * s + p.Z * co); var r = q.Radius * size;
            if (thick > 0 && Vector3.DistanceSquared(eye, w) <= near) mist.Add(new PlacesPart.SmokeAsk(w, r, q.Strength * thick, 0, id));
            if (lit > 0.001f) glow.Add(new PlaceInstance { Place = new Vector4(w - Vector3.UnitY * (r * 0.9f), 0), State = new Vector4(1, 1, 0, 0), Move = new Vector4(0, 0, (seed + j * 0.173f) % 1, 0), Tint = new Vector4(1, 0.74f, 0.46f, 0), Light = new Vector4(lit, look.BreathsPerMinute / 60, MathF.Max(0.05f, r * 0.8f), Glow) });
        }
    }

    /// <summary>The glow piece: a small round ball (radius 1, scaled by Light.Z) on the fire layer, which the place shader lights pale amber, breathing, when Light.W is <see cref="Glow"/>.</summary>
    public static PlaceModel GlowModel()
    {
        const int around = 8, rings = 5; var v = new List<PlaceVertex>(); var ix = new List<uint>();
        for (var r = 0; r <= rings; r++)
            for (var a = 0; a <= around; a++)
            {
                var (st, ct) = MathF.SinCos(MathF.PI * r / rings); var (sp, cp) = MathF.SinCos(MathF.Tau * a / around); var n = new Vector3(st * cp, ct, st * sp);
                v.Add(new PlaceVertex { Position = n, U = (Half)0, V = (Half)0, Nx = (sbyte)(n.X * 127), Ny = (sbyte)(n.Y * 127), Nz = (sbyte)(n.Z * 127), Tx = (sbyte)(-sp * 127), Tz = (sbyte)(cp * 127), Hand = 127, Light = 255, Open = 255, Whole = 255, Layer = 16 });
            }
        for (var r = 0; r < rings; r++) for (var a = 0; a < around; a++) { uint i = (uint)(r * (around + 1) + a), j = i + around + 1; ix.AddRange([i, j, i + 1, i + 1, j, j + 1]); }
        var level = new PlaceLevel([.. v], [.. ix], ix.Count);
        return new PlaceModel("vent_glow", -Vector3.One, Vector3.One, [level, level, level], [], [], []) { Grown = true };
    }
}
