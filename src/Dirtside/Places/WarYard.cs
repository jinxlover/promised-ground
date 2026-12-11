using System.Numerics;
using Dirtside.Live;
using Dirtside.Play;
using Dirtside.Sim;

namespace Dirtside.Places;

/// <summary>
/// The war's buildings as plain boxes of the right size, anywhere on the planet: a front with a door and a pale path, a colour for what it is, an orange edge for ours and a green
/// one for theirs, a light while it works, its goods piled beside it, rubble when it has fallen. Until there are models.
/// v0.1.1 (bugwire): theirs are stand-ins in the bug works' own colours (turf, paste, shell, copper rib, amber sap): no orange rails while they grow (orange is ours), they rise
/// with their newest course dark and wet, nothing on them glows, and their ruins are slumped pieces, not soot-black masonry.
/// </summary>
public sealed class WarYard : ILivePart
{
    private sealed class Site { public int Id, Version, Full, Busy, Good, Seen, Inside, Age; public bool Roof; public PlaceView P; public BuildingInfo K; public required BoxLot Lot; }
    private readonly BoxPass? _pass; private readonly IWar? _war; private readonly Dictionary<int, Site> _sites = []; private BuildingInfo?[] _info = []; private int _round; private readonly List<int> _gone = [];
    private HoleDraw? _holes; // v0.1.2 (C0): the power, belt and fence draws went with them
    private BoxLot _l = null!; private float _built, _hurt, _high; private Dice _d; private bool _roof, _bugs; private int _inside;
    // v0.1.1 (bugwire): the bug works' stand-in colours, from their materials (tools/blender/humans/make_materials.py, the seven bug layers).
    private static readonly Vector3 Turf = new(0.15f, 0.12f, 0.14f), Paste = new(0.40f, 0.36f, 0.30f), Shell = new(0.28f, 0.19f, 0.11f), Copper = new(0.17f, 0.11f, 0.07f), Seam = new(0.09f, 0.22f, 0.16f),
        Sap = new(0.50f, 0.28f, 0.05f), Wet = new(0.045f, 0.040f, 0.035f), Throat = new(0.008f, 0.006f, 0.008f),
        Char = new(0.032f, 0.027f, 0.024f); // v0.3.5 (v035-siege, C13): a ruin of ours that fell burning

    public string Name => "buildings";
    public int Order => 62;
    public string? Summary => _pass is null ? null : $"{_sites.Count} buildings, {_pass.LastBoxes} boxes in view";

    public WarYard(LiveContext c)
    {
        if (c.Sim is not IWar { AtWar: true } war) return; _war = war; _pass = new BoxPass(c.Gpu, c.Renderer.Lighting); _pass.SetOrigin(c.OriginX, c.OriginZ); c.Renderer.Opaque.Add(_pass); c.Renderer.Casters.Add(_pass);
        _holes = new HoleDraw(c, war); // Build 4 draw hook
        var kinds = war.BuildingKinds; _info = [.. c.Sim.Kinds.Select(k => { foreach (var b in kinds) if (k.IsPlace && b.Name == k.Name) return (BuildingInfo?)b; return null; })];
    }

    public void OnTick(LiveContext c)
    {
        if (_pass is null || !c.Due(c.Sim.Tick - 1, 4) && _round > 0) return; _round++; var eye = c.Camera.Position(c.Aspect); var roofFrom = InterfaceData.Now.Bunker.RoofFrom;
        foreach (ref readonly var p in c.Sim.Places)
        {
            if (p.Kind >= _info.Length || _info[p.Kind] is not { } k || !Boxed(k)) continue; /* bug holes: HoleDraw */ if (Modelled(k.Name) && (p.Health <= 0.001f && p.Built >= 1 || p.Built <= 0)) continue; /* Build 5: a modelled kind's ruin and ghost are PlacesPart's */
            var fresh = !_sites.TryGetValue(p.Id, out var s); int full = (int)MathF.Ceiling(p.Full * 8), busy = p.Busy > 0.05f ? 1 : 0, good = p.Holds.Item, age = (int)(p.RuinAge * 40);
            // A bunker seen from nearer than bunker.roofFrom (interface.json) is drawn cut away, its men at their ports; further off its roof hides them, with a pip on it for each.
            var bunker = k.Does == Purpose.Bunker; var roof = !bunker || Vector3.Distance(eye, new Vector3((float)(p.X - c.OriginX), c.Sim.Ground(p.X, p.Z) + k.Height, (float)(p.Z - c.OriginZ))) >= roofFrom; int inside = bunker ? p.Inside : 0;
            if (fresh) { _sites[p.Id] = s = new Site { Lot = new BoxLot() }; _pass.Lots.Add(s.Lot); } s!.Seen = _round; if (!fresh && s.Version == p.Version && s.Full == full && s.Busy == busy && s.Good == good && s.Roof == roof && s.Inside == inside && s.Age == age) continue;
            if (fresh || s.Version != p.Version || s.Full != full || s.Roof != roof || s.Inside != inside || s.Age != age) _pass.Changed(); (s.Id, s.Version, s.Full, s.Busy, s.Good, s.Roof, s.Inside, s.P, s.K, s.Age) = (p.Id, p.Version, full, busy, good, roof, inside, p, k, age); _roof = roof; _inside = inside; Build(c.Sim, s.Lot, p, k, full, busy);
        }
        _gone.Clear(); foreach (var (id, s) in _sites) if (s.Seen != _round) _gone.Add(id); foreach (var id in _gone) { _pass.Lots.Remove(_sites[id].Lot); _sites.Remove(id); _pass.Changed(); }
    }

    public void Frame(LiveContext c)
    {
        if (_pass is null) return; _pass.SetOrigin(c.OriginX, c.OriginZ); _holes!.Frame(c); if (_sites.Count == 0) return;
        // The cut-away follows the camera every frame, so zooming in while the game is paused still takes the roof off (OnTick runs only when the rules step).
        var eye = c.Camera.Position(c.Aspect); var roofFrom = InterfaceData.Now.Bunker.RoofFrom;
        foreach (var s in _sites.Values)
        {
            if (s.K.Does != Purpose.Bunker) continue; var roof = Vector3.Distance(eye, new Vector3((float)(s.P.X - c.OriginX), c.Sim.Ground(s.P.X, s.P.Z) + s.K.Height, (float)(s.P.Z - c.OriginZ))) >= roofFrom; if (roof == s.Roof) continue;
            s.Roof = _roof = roof; _inside = s.Inside; Build(c.Sim, s.Lot, s.P, s.K, s.Full, s.Busy); _pass.Changed();
        }
    }

    private void Put(float x, float y, float z, float hx, float h, float hz, Vector3 colour, float glow = 0, float dirt = 1, float turn = 0)
    {
        if (y >= _high) return; var rising = _bugs && _built < 1 && y + h > _high; h = MathF.Min(h, _high - y); var (s, c) = MathF.SinCos(_yaw); if (glow == 0) colour *= 1 - (_bugs ? 0.35f : 0.7f) * _hurt; else if (_built < 1) glow = 0;
        if (rising) { colour = Vector3.Lerp(colour, Wet, 0.8f); dirt = 0; } // v0.1.1 (bugwire): a bug work's newest course, cut by its growth, is wet dark paste
        if (_bugs) glow = 0; // theirs never glow
        _l.Boxes.Add(new Box { At = new Vector4(x * c + z * s, y, -x * s + z * c, _yaw + turn), Half = new Vector4(hx, h, hz, glow), Colour = new Vector4(colour, dirt) });
    }
    private float _yaw;

    /// <summary>Build 5 (item 9, b5-ghosts): whether this kind is drawn as boxes here (lines are drawn by the land and their own parts, bug holes by HoleDraw). The ghosts ask the same.
    /// Build 5 (buildings-wire W4, item 8): not a kind with a model of its own (assets/places/&lt;kind&gt;.place): PlacesPart draws it, its ruin and its ghost.</summary>
    public static bool DrawsBoxes(in BuildingInfo k) => Boxed(k) && !Modelled(k.Name);
    /// <summary>v0.1.2 (warart): barbed wire and tank traps are drawn piece by piece from their own models (barbed_wire_*.place, tank_traps_*.place; the defences track), never as boxes.</summary>
    private static bool Boxed(in BuildingInfo k) => !k.Does.IsLine() && k.Does is not (Purpose.BugHole or Purpose.Wire or Purpose.Traps);
    /// <summary>v0.1.2 (warart): the piece models a line kind is drawn with instead of a model of its own (null: it has none, or is not drawn in pieces). Every state of the wire
    /// (whole, sagging, cut, pressed flat) and its end picket; a tank trap standing and thrown aside. NoStandInPlacesTests checks each loads.</summary>
    public static string[]? PiecesOf(Purpose does) => does switch { Purpose.Wire => WirePieces, Purpose.Traps => TrapPieces, Purpose.Mines => MinePieces /* v0.3.2 (v032-field) */, _ => null };
    public static readonly string[] MinePieces = ["land_mine_armed", "land_mine_found", "land_mine_hole"];
    public static readonly string[] WirePieces = ["barbed_wire_whole", "barbed_wire_sagging", "barbed_wire_cut", "barbed_wire_flat", "barbed_wire_picket"], TrapPieces = ["tank_traps_standing", "tank_traps_thrown"];
    /// <summary>Build 5 (buildings-wire W4): the kind has its own model file (a names.json stand-in does not count). Asked once a kind; the answer is kept.</summary>
    public static bool Modelled(string kind) { lock (Own) { if (!Own.TryGetValue(kind, out var m)) Own[kind] = m = PlaceModel.Exists(kind); return m; } }
    private static readonly Dictionary<string, bool> Own = [];
    /// <summary>A WarYard that only shapes boxes (no pass, no part of a run): the ghosts use it to show exactly what will stand there.</summary>
    public static WarYard Shaper() => new();
    private WarYard() { }
    /// <summary>The boxes of a building as it will look finished and whole, into <paramref name="lot"/> (relative to the lot; the lot's place and height filled in). radius: the kind's size
    /// in the rules when war.json gives none. Nothing is made but what the lot's list needs the first time.</summary>
    public void Shape(ISimView sim, in PlaceView p, in BuildingInfo k, BoxLot lot, float radius = 1.5f) { _radius = radius; _roof = true; _inside = 0; Build(sim, lot, p, k, 0, 0); _radius = -1; }
    private float _radius = -1;

    private void Build(ISimView sim, BoxLot lot, in PlaceView p, in BuildingInfo k, int full, int busy)
    {
        float w = k.HalfWide > 0 ? k.HalfWide : MathF.Max(1.5f, _radius >= 0 ? _radius : p.Kind < sim.Kinds.Count ? sim.Kinds[p.Kind].Radius : 1.5f), d = k.HalfDeep > 0 ? k.HalfDeep : w, h = k.Height; _l = lot; lot.Boxes.Clear(); lot.X = p.X; lot.Z = p.Z; lot.Radius = MathF.Sqrt(w * w + d * d + h * h / 4) + 3; lot.Height = h; _yaw = p.Yaw; _d = new Dice((ulong)(uint)p.Id * 977);
        // The floor lies on the middle of its ground; its foot goes down to the lowest corner.
        var (s, co) = MathF.SinCos(p.Yaw); float lo = 1e9f, hi = -1e9f, mid = sim.Ground(p.X, p.Z); for (var i = 0; i < 4; i++) { float x = (i & 1) == 0 ? -w : w, z = i < 2 ? -d : d; var g = sim.Ground(p.X + x * co + z * s, p.Z - x * s + z * co); lo = MathF.Min(lo, g); hi = MathF.Max(hi, g); } lo = MathF.Min(lo, mid); hi = MathF.Max(hi, mid); lot.Y = lo + (hi - lo) * 0.6f;
        _built = p.Built; _hurt = 1 - p.Health; _high = 1e9f; var bugs = _bugs = p.Side == Side.Bugs; var main = WarLook.Of(k.Name, k.Does, k.Side); var team = bugs ? Seam : WarLook.Ours; /* v0.1.1 (bugwire): theirs marked by copper seams, not a bright green */ var deep = lot.Y - lo + 0.6f; var earth = new Vector3(0.12f, 0.09f, 0.06f); var steel = new Vector3(0.10f, 0.105f, 0.11f); var pale = new Vector3(0.42f, 0.39f, 0.33f);
        if (Modelled(k.Name)) { Beside(lot, p, k, w, d, h, full); return; } // Build 5 (buildings-wire W4): the model is PlacesPart's; here only what it does not show
        if (p.Health <= 0.001f && p.Built >= 1)
        {
            // Fallen: broken pieces of its own colour, black with soot, no higher than a man. Build 5 (buildings-wire W4): sinking into the ground as the ruin fades (war.json ruins.fade).
            lot.Y -= p.RuinAge * (0.44f * MathF.Max(h, 3) + 0.5f); var charred = !bugs && p.Charred; /* v0.3.5 (v035-siege, C13): ours that fell burning: char */ _hurt = bugs ? 0.3f : charred ? 1 : 0.75f; Put(0, -deep, 0, w * 0.95f, deep + 0.15f, d * 0.95f, bugs ? Turf * 0.8f : charred ? Char : earth * 0.7f);
            // v0.1.1 (bugwire): a fallen bug work is slumped shell, paste and copper ribs (the ribs stand last), not soot-black masonry and iron
            for (var i = 0; i < 12; i++) { var r = _d.Range(0.1f, 0.34f); Put(_d.Range(-0.8f, 0.8f) * w, 0, _d.Range(-0.8f, 0.8f) * d, w * r, _d.Range(0.05f, 0.22f) * MathF.Max(h, 3), d * _d.Range(0.06f, 0.3f), bugs ? (i % 3 == 0 ? Copper : i % 3 == 1 ? Shell : Paste) : (i % 3 == 0 ? steel : main) * (charred ? 0.28f : 1), 0, 1, _d.Range(0, 3)); }
            if (bugs) for (var i = 0; i < 3; i++) { var a = i * 2.1f + _d.Range(0, 1); Put(MathF.Cos(a) * w * 0.4f, 0, MathF.Sin(a) * d * 0.4f, 0.12f, MathF.Max(h, 3) * _d.Range(0.25f, 0.45f), 0.12f, Copper, 0, 1, a); }
            lot.Big = 5; return;
        }
        // Build 5 (item 9, b5-ghosts): ours ordered and not begun stand only as ghosts (GhostPass); while they rise, the ghost shows the rest, so no rails. Theirs have none either (v0.1.1): they rise from the ground.
        if (!bugs && _built <= 0) { lot.Big = 0; return; }
        Put(0, -deep, 0, w, deep + 0.12f, d, bugs ? Turf : new Vector3(0.20f, 0.185f, 0.16f)); if (_built < 1) _high = MathF.Max(0.15f, _built * h); // v0.1.1 (bugwire): no rails round theirs: it rises, its newest course wet
        // The front: a pale path to a dark door. Every building has it, whatever it is.
        if (k.Does is not (Purpose.Gun or Purpose.Bunker or Purpose.Crate or Purpose.SkyGun or Purpose.GunNest /* v0.3.4 (v034-sky): no door path, as a pit */)) { Put(0, -deep, d + 1.6f, MathF.Min(w * 0.3f, 2.4f), deep + 0.08f, 1.6f, bugs ? Paste * 0.8f : pale * 0.75f); Put(0, 0, d + 2.4f, MathF.Min(w * 0.3f, 2.4f) * 1.3f, 0.16f, 0.22f, team, 0, 0); }
        switch (k.Does)
        {
            case Purpose.Headquarters when !bugs: Ship(w, d, h, main, team, steel, busy); break;
            case Purpose.Headquarters: Hive(w, d, h, main, team); break;
            case Purpose.Mine when !bugs: Mine(w, d, h, main, team, steel, busy); break;
            case Purpose.Farm when !bugs: for (var i = 0; i < 5; i++) Put((i - 2) * w * 0.38f, 0.1f, -d * 0.12f, w * 0.13f, 0.35f + 0.5f * _d.Unit(), d * 0.80f, i % 2 == 0 ? main : new Vector3(0.30f, 0.27f, 0.06f), 0, 1); Put(w * 0.62f, 0, d * 0.72f, w * 0.28f, MathF.Max(2.2f, h), d * 0.2f, pale * 0.6f); Put(w * 0.62f, MathF.Max(2.2f, h), d * 0.72f, w * 0.32f, 0.2f, d * 0.24f, team, 0, 0); break;
            case Purpose.Works: Works(w, d, h, main, team, steel, busy, k.Name.StartsWith("gun", StringComparison.Ordinal)); break;
            case Purpose.Depot:
                Put(0, 0, -d * 0.92f, w, h * 0.55f, d * 0.08f, main); Put(-w * 0.94f, 0, 0, w * 0.06f, h * 0.55f, d, main); Put(w * 0.94f, 0, 0, w * 0.06f, h * 0.55f, d, main); for (var i = 0; i < 4; i++) Put((i & 1) == 0 ? -w * 0.94f : w * 0.94f, 0, i < 2 ? -d * 0.94f : d * 0.94f, 0.14f, h, 0.14f, steel); Put(0, h - 0.2f, -d * 0.45f, w, 0.2f, d * 0.55f, main * 1.3f); Put(0, h - 0.12f, d * 0.08f, w, 0.16f, 0.14f, team, 0, 0); break;
            case Purpose.Gun or Purpose.SkyGun or Purpose.GunNest /* v0.3.4 (v034-sky): trodden earth round it, as a pit's */: Ring(w, d, h, new Vector3(0.20f, 0.15f, 0.09f)); break;
            case Purpose.Crate: Put(0, 0, 0, w * 0.95f, h * 0.82f, d * 0.95f, main); Put(0, h * 0.82f, 0, w * 0.97f, h * 0.18f, d * 0.97f, main * 0.5f); break; // v0.1.1 (A2): an olive-drab box with a darker lid
            case Purpose.Bunker when !bugs: Bunker(w, d, h, deep, main, team, steel, pale); break;
            case Purpose.Mine: Ring(w, d, h * 0.5f, bugs ? Paste : main); Put(-w * 0.4f, 0, -d * 0.4f, w * 0.35f, h, d * 0.3f, bugs ? main : main * 0.8f, 0, 1, 0.5f); Put(0, h * 0.5f, -d * 0.86f, w * 0.5f, 0.2f, d * 0.08f, team, 0, 0); break; // theirs: a pale paste rim
            case Purpose.Farm: for (var i = 0; i < 7; i++) { var a = i * 0.9f; Put(MathF.Cos(a) * w * 0.58f, 0.1f, MathF.Sin(a) * d * 0.58f, w * 0.20f, 0.6f + h * 0.5f * _d.Unit(), d * 0.20f, bugs ? (i % 2 == 0 ? Sap : Paste) : i % 2 == 0 ? main : new Vector3(0.34f, 0.19f, 0.02f), 0, 1, a); } Put(0, 0.1f, 0, w * 0.2f, h, d * 0.2f, bugs ? Throat * 4 : team * 0.7f, 0, 1, 0.78f); break; // theirs (ours as before): amber sap pods, a dark pool
            case Purpose.Tower: Put(0, 0, 0, w * 0.8f, h * 0.2f, d * 0.8f, Turf, 0, 1, 0.78f); for (var i = 0; i < 4; i++) { var a = i * MathF.PI / 2 + 0.4f; Put(MathF.Cos(a) * w * 0.35f, 0, MathF.Sin(a) * d * 0.35f, w * 0.10f, h * (0.75f + 0.25f * _d.Unit()), d * 0.10f, i % 2 == 0 ? Paste : Copper, 0, 1, a); } Put(0, h * 0.7f, 0, w * 0.25f, h * 0.12f, d * 0.25f, team, 0, 0, 0.4f); break; // the Comb: paste tubes, copper ribs, green only in the seams
            case Purpose.Burrow: Put(0, 0, -d * 0.2f, w, h * 0.5f, d * 0.7f, Turf); Put(0, h * 0.5f, -d * 0.3f, w * 0.65f, h * 0.5f, d * 0.45f, Turf * 0.85f, 0, 1, 0.3f); Put(0, 0, d * 0.5f, w * 0.55f, h * 0.55f, 0.3f, Shell, 0, 1); Put(0, 0, d * 0.5f, w * 0.45f, h * 0.45f, 0.35f, Throat, 0, 0); break; // a shell collar round a dark mouth
            default: Put(0, 0, 0, w * 0.95f, h, d * 0.95f, main); break;
        }
        lot.Big = Math.Min(lot.Boxes.Count, k.Does == Purpose.Headquarters ? 12 : 9); if (_built < 1) return;
        // What it holds, piled where one sees it: one pile for every eighth of its room.
        if (full > 0 && p.Holds.Any) { var good = WarLook.Of((Good)p.Holds.Item); var inside = k.Does == Purpose.Depot; for (var i = 0; i < full; i++) Put(inside ? ((i & 3) - 1.5f) * w * 0.42f : w + 1.2f, 0.12f, inside ? (i < 4 ? -0.45f : 0.2f) * d : (i - 3.5f) * MathF.Min(1.7f, d * 0.22f), inside ? w * 0.17f : 0.75f, 0.9f + 0.5f * _d.Unit(), inside ? d * 0.25f : 0.65f, good * _d.Range(0.8f, 1.2f), 0, 1, _d.Range(-0.1f, 0.1f)); }
        if (_hurt > 0.5f) for (var i = 0; i < 4; i++) Put(_d.Range(-1.1f, 1.1f) * w, 0, d * _d.Range(1.05f, 1.2f), _d.Range(0.4f, 1.1f), _d.Range(0.2f, 0.7f), _d.Range(0.3f, 0.8f), main * 0.6f, 0, 1, _d.Range(0, 3));
    }

    /// <summary>Build 5 (buildings-wire W4): beside a kind's own model, what the model does not show: on a bunker's roof one
    /// orange pip for each man inside (the roof piece is on from afar). The rails, door, path and boxes are gone: the model and the ghost show them.</summary>
    private void Beside(BoxLot lot, in PlaceView p, in BuildingInfo k, float w, float d, float h, int full)
    {
        lot.Big = 0; if (p.Built < 1 || p.Health <= 0.001f || p.Side == Side.Bugs) return; // v0.1.1 (bugwire): a grown bug work shows what it holds itself (its broken ore, its pods): no boxes beside it
        // v0.1.3 (look, playtest #24): what a modelled building holds and its model does not show lies beside it as the good's own pile model (PlacesPart.GoodsBeside), no boxes.
        if (k.Does == Purpose.Bunker && _roof) for (var i = 0; i < _inside; i++) Put((i % 6 - 2.5f) * 0.75f, PlacesPart.Current?.TopOf(k.Name) ?? h, -d * 0.2f + i / 6 * 0.8f, 0.17f, 0.22f, 0.17f, WarLook.Ours, 0.4f, 0);
        lot.Big = lot.Boxes.Count;
    }

    /// <summary>
    /// The bunker (item 7), a stand-in of plain boxes laid out as war.json's ports are: concrete walls 0.8 m thick, three rifle slits in front and two on each side (dark bands at 1.4 m),
    /// a machine gun nest in each front corner (a dark recess, a black barrel, an orange tip), a steel door with a pale frame at the back and the path from it. Near the camera it is
    /// cut away (no roof: the men show at their ports); further off the roof is on, with one orange pip on it for each man inside.
    /// </summary>
    private void Bunker(float w, float d, float h, float deep, Vector3 main, Vector3 team, Vector3 steel, Vector3 pale)
    {
        const float t = 0.4f, low = 1.4f, slit = 0.25f, gap = 0.3f; var wall = h - 0.35f; var dark = new Vector3(0.012f, 0.011f, 0.010f); var up = low + slit; var nest = 0.68f * w;
        Put(0, -deep, -d - 1.6f, 1.4f, deep + 0.08f, 1.6f, pale * 0.75f); Put(0, 0.02f, 0, w - 2 * t, 0.05f, d - 2 * t, main * 0.55f); // the path to the back door; the floor
        // Front: solid below and above the slits; between them, pieces of wall with gaps at -0.4w, 0, 0.4w; the corners open for the nests.
        Put(0, 0, d - t, w, low, t, main); Put(0, up, d - t, w, wall - up, t, main);
        foreach (var (a, b) in (ReadOnlySpan<(float, float)>)[(-nest, -0.4f * w - gap), (-0.4f * w + gap, -gap), (gap, 0.4f * w - gap), (0.4f * w + gap, nest)]) Put((a + b) / 2, low, d - t, (b - a) / 2, slit, t, main);
        foreach (var x in (ReadOnlySpan<float>)[-0.4f * w, 0, 0.4f * w]) Put(x, low, d - t, gap, slit, t * 0.6f, dark, 0, 0);
        // Sides: the same, slits at +-0.34 of the depth.
        for (var side = -1; side <= 1; side += 2)
        {
            var x = side * (w - t); Put(x, 0, 0, t, low, d, main * 0.95f); Put(x, up, 0, t, wall - up, d, main * 0.95f);
            foreach (var (a, b) in (ReadOnlySpan<(float, float)>)[(-d, -0.34f * d - gap), (-0.34f * d + gap, 0.34f * d - gap), (0.34f * d + gap, d - 2 * t)]) Put(x, low, (a + b) / 2, t, slit, (b - a) / 2, main * 0.95f);
            foreach (var z in (ReadOnlySpan<float>)[-0.34f * d, 0.34f * d]) Put(x, low, z, t * 0.6f, slit, gap, dark, 0, 0);
            // The nest in this front corner, angled out 45 degrees: a dark recess, the barrel, its orange tip.
            float nx = side * 0.84f * w, nz = d - t, ox = side * 0.7071f, oz = 0.7071f; Put(nx, low - 0.1f, nz, 0.5f, slit + 0.25f, t * 0.7f, dark, 0, 0, -side * 0.785f);
            Put(nx + ox * 0.55f, low + 0.08f, nz + oz * 0.55f, 0.06f, 0.12f, 0.5f, steel * 0.6f, 0, 1, -side * 0.785f); Put(nx + ox * 1.05f, low + 0.06f, nz + oz * 1.05f, 0.08f, 0.16f, 0.08f, WarLook.Ours, 0.3f, 0);
        }
        // Back: wall either side of the steel door, a lintel over it; the door shut, in a pale frame.
        var side2 = (w - 1.2f) / 2; Put(-(1.2f + side2), 0, -d + t, side2, wall, t, main * 0.9f); Put(1.2f + side2, 0, -d + t, side2, wall, t, main * 0.9f); Put(0, 2.2f, -d + t, 1.2f, wall - 2.2f, t, main * 0.9f);
        Put(0, 0, -d + 0.1f, 1.15f, 2.15f, 0.08f, steel * 1.4f); Put(-1.22f, 0, -d + 0.05f, 0.07f, 2.25f, 0.12f, pale); Put(1.22f, 0, -d + 0.05f, 0.07f, 2.25f, 0.12f, pale); Put(0, 2.2f, -d + 0.05f, 1.29f, 0.07f, 0.12f, pale);
        if (!_roof) { Put(0, wall, d - t, w, 0.06f, 0.06f, team, 0, 0); return; } // cut away: an orange line along the front says it is ours
        Put(0, wall, 0, w + 0.5f, 0.35f, d + 0.5f, main * 1.08f); Put(0, wall + 0.35f, d + 0.4f, w * 0.6f, 0.05f, 0.08f, team, 0, 0);
        for (var i = 0; i < _inside; i++) Put((i % 6 - 2.5f) * 0.75f, wall + 0.35f, -d * 0.2f + i / 6 * 0.8f, 0.17f, 0.22f, 0.17f, WarLook.Ours, 0.4f, 0); // one pip a man inside
    }

    /// <summary>A bank all round, lower at the front.</summary>
    private void Ring(float w, float d, float h, Vector3 c) { var t = MathF.Min(w, d) * 0.16f; Put(0, 0, -d, w + t, h, t, c); Put(-w, 0, 0, t, h, d, c * 0.92f); Put(w, 0, 0, t, h, d, c * 1.05f); Put(0, 0, d, w * 0.55f, h * 0.5f, t, c * 0.9f); }

    private void Mine(float w, float d, float h, Vector3 main, Vector3 team, Vector3 steel, int busy)
    {
        h = MathF.Max(h, 3); Put(-w * 0.35f, 0, -d * 0.35f, w * 0.55f, h * 0.55f, d * 0.5f, main); Put(-w * 0.35f, h * 0.55f, -d * 0.35f, w * 0.60f, 0.2f, d * 0.55f, main * 0.45f); Put(-w * 0.35f, h * 0.50f, d * 0.21f, w * 0.60f, 0.3f, 0.1f, team, 0, 0); foreach (var (x, z) in (ReadOnlySpan<(float, float)>)[(0.15f, -0.15f), (0.75f, -0.15f), (0.15f, 0.45f), (0.75f, 0.45f)]) Put(x * w, 0, z * d, 0.17f, h * 1.25f, 0.17f, steel);
        Put(w * 0.45f, h * 1.25f, d * 0.15f, w * 0.38f, 0.25f, d * 0.38f, steel * 1.5f); Put(w * 0.45f, h * 1.25f + 0.25f, d * 0.15f, 0.2f, 0.9f, d * 0.22f, main * 1.3f); Put(w * 0.45f, 0.12f, d * 0.15f, w * 0.26f, 0.35f, d * 0.26f, new Vector3(0.02f, 0.016f, 0.012f), 0, 0); Put(-w * 0.35f, 0, d * 0.16f, w * 0.2f, h * 0.36f, 0.08f, new Vector3(0.015f, 0.013f, 0.012f), 0, 0); Lamp(-w * 0.35f, h * 0.42f, d * 0.2f, busy);
    }

    private void Works(float w, float d, float h, Vector3 main, Vector3 team, Vector3 steel, int busy, bool guns)
    {
        Put(0, 0, -d * 0.06f, w * 0.96f, h * 0.68f, d * 0.88f, main); Put(0, h * 0.68f, -d * 0.06f, w, h * 0.05f, d * 0.94f, main * 0.6f); if (guns) Put(0, h * 0.73f, -d * 0.06f, w * 0.35f, h * 0.22f, d * 0.94f, main * 1.5f); else for (var i = 0; i < 3; i++) Put((i - 1) * w * 0.6f, h * 0.73f, -d * 0.1f, w * 0.18f, h * 0.17f, d * 0.75f, main * 1.35f);
        Put(0, h * 0.62f, d * 0.85f, w * 0.97f, h * 0.07f, 0.12f, team, 0, 0); Put(-w * 0.68f, 0, -d * 0.72f, w * 0.10f, h * 1.45f, w * 0.10f, steel * 1.2f); if (!guns) Put(-w * 0.36f, 0, -d * 0.72f, w * 0.10f, h * 1.3f, w * 0.10f, steel * 1.2f);
        Put(0, 0, d * 0.84f, w * 0.32f, h * 0.46f, 0.1f, new Vector3(0.015f, 0.013f, 0.012f), 0, 0); if (guns) { Put(-w * 0.45f, 0, d * 1.0f, 0.2f, h * 0.8f, 0.2f, steel); Put(w * 0.45f, 0, d * 1.0f, 0.2f, h * 0.8f, 0.2f, steel); Put(0, h * 0.8f, d * 1.0f, w * 0.52f, 0.35f, 0.25f, WarLook.Ours * 0.8f); }
        for (var i = -1; i <= 1; i += 2) Lamp(i * w * 0.62f, h * 0.3f, d * 0.84f, busy); Lamp(0, h * 0.50f, d * 0.86f, busy);
    }
    private void Lamp(float x, float y, float z, int busy) => Put(x, y, z, 0.45f, 0.35f, 0.08f, busy > 0 ? new Vector3(1, 0.55f, 0.18f) : new Vector3(0.05f, 0.05f, 0.05f), busy > 0 ? 0.5f : 0, 0);

    /// <summary>The ship lies where it came down: hull, bridge over the front, four engines behind, its ramp open.</summary>
    private void Ship(float w, float d, float h, Vector3 main, Vector3 team, Vector3 steel, int busy)
    {
        Put(0, h * 0.10f, -d * 0.04f, w * 0.62f, h * 0.46f, d * 0.90f, main); Put(0, h * 0.56f, -d * 0.12f, w * 0.46f, h * 0.18f, d * 0.72f, main * 1.12f); Put(0, h * 0.74f, d * 0.30f, w * 0.30f, h * 0.26f, d * 0.16f, main * 0.8f); Put(0, h * 0.84f, d * 0.465f, w * 0.27f, h * 0.09f, 0.12f, new Vector3(1, 0.62f, 0.25f), 0.35f, 0);
        for (var i = -1; i <= 1; i += 2) { Put(i * w * 0.80f, 0, -d * 0.58f, w * 0.18f, h * 0.50f, d * 0.36f, steel * 1.6f); Put(i * w * 0.80f, 0, d * 0.42f, w * 0.14f, h * 0.30f, d * 0.26f, steel * 1.6f); Put(i * w * 0.62f, h * 0.44f, -d * 0.04f, w * 0.015f, h * 0.06f, d * 0.88f, team, 0, 0); }
        for (var i = 0; i < 4; i++) Put((i - 1.5f) * w * 0.28f, h * 0.2f, -d * 0.97f, w * 0.10f, h * 0.2f, d * 0.05f, new Vector3(0.02f, 0.02f, 0.022f), 0, 0);
        Put(0, h * 0.10f, d * 0.865f, w * 0.30f, h * 0.30f, 0.12f, new Vector3(0.012f, 0.011f, 0.010f), 0, 0); Put(0, 0, d * 0.95f, w * 0.28f, 0.45f, d * 0.10f, steel * 1.8f); Put(-w * 0.38f, h * 0.74f, -d * 0.30f, 0.3f, h * 0.7f, 0.3f, steel); Put(-w * 0.38f, h * 1.40f, -d * 0.30f, 1.6f, 0.2f, 0.2f, steel); for (var i = -1; i <= 1; i += 2) Lamp(i * w * 0.4f, h * 0.36f, d * 0.87f, 1 + busy);
    }

    /// <summary>Theirs: tall copper ribs standing in the wind round a dark heap, nurseries at its foot.</summary>
    private void Hive(float w, float d, float h, Vector3 main, Vector3 team)
    {
        // v0.1.1 (bugwire): a turfed household mound, paste tubes and copper ribs, nursery domes of shell, a resin crown (no glow), a dark gate.
        main = Turf; Put(0, 0, 0, w * 0.78f, h * 0.22f, d * 0.78f, main); Put(0, h * 0.22f, 0, w * 0.55f, h * 0.22f, d * 0.55f, main * 0.85f, 0, 1, 0.5f); Put(0, h * 0.44f, 0, w * 0.34f, h * 0.24f, d * 0.34f, main * 0.75f, 0, 1, 0.2f);
        for (var i = 0; i < 9; i++) { var a = i * MathF.Tau / 9 + 0.2f; var r = i % 2 == 0 ? 0.50f : 0.72f; Put(MathF.Cos(a) * w * r, 0, MathF.Sin(a) * d * r, w * 0.035f, h * (i % 2 == 0 ? 1.15f : 0.80f), d * 0.11f, i % 3 == 0 ? Seam : i % 3 == 1 ? Copper : Paste, 0, 1, -a); }
        for (var i = 0; i < 6; i++) { var a = i * MathF.Tau / 6 + 0.5f; Put(MathF.Cos(a) * w * 0.88f, 0, MathF.Sin(a) * d * 0.88f, w * 0.13f, h * 0.13f, d * 0.13f, Shell, 0, 1, a); } Put(0, h * 0.68f, 0, w * 0.12f, h * 0.08f, d * 0.12f, Sap, 0, 0); Put(0, 0, d * 0.80f, w * 0.16f, h * 0.11f, 0.3f, new Vector3(0.008f, 0.006f, 0.008f), 0, 0);
    }

    public void Dispose() { _holes?.Dispose(); _pass?.Dispose(); }
}
