using System.Numerics;
using Dirtside.Ground;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>A place where shots and deaths have been lately.</summary>
public struct Fight { public float X, Z, Heat; public long Since; }

/// <summary>
/// What our side knows of the planet, for the map and the markers: which land somebody has seen, where bugs were last seen, where there is fighting, what alarms there were.
/// Worked out from what the rules show, a few times a second; it never decides anything. <see cref="Seen"/> and <see cref="Bugs"/> are what a save has to keep.
/// Also the land's map itself, and the keys that find things.
/// </summary>
public sealed class WarSight : IPlayPart
{
    private const int Side = IWar.SeenSide;
    private readonly IWar _war = null!; private readonly PlayContext _c; private readonly KnownBugs[] _bugs = new KnownBugs[512]; private int _bugsN, _version = -1; private readonly Fight[] _fights = new Fight[24]; private int _fightsN; private bool _fresh = true, _freshUi = true;
    private readonly GroupInfo[] _groups = new GroupInfo[512]; private readonly BuildingNow[] _buildings = new BuildingNow[1300]; private readonly News[] _news = new News[64]; private int _alarm; private float _alarmAt = -99, _now; private readonly (Vector2 At, float Width)?[] _views = new (Vector2, float)?[4];

    public string Name => "Finding";
    public int Order => 5;
    /// <summary>The land as a picture.</summary>
    public LandMap Map { get; } = null!;
    public double Half => Map.Half;
    /// <summary>256 x 256 squares, north edge first: 0 nobody has been near, 255 seen.</summary>
    public byte[] Seen { get; } = new byte[Side * Side];
    /// <summary>The groups as they are now, buildings and alarms; asked for once a frame for everybody.</summary>
    public ReadOnlySpan<GroupInfo> Groups => _groups.AsSpan(0, GroupsN); public int GroupsN { get; private set; }
    public ReadOnlySpan<BuildingNow> Buildings => _buildings.AsSpan(0, BuildingsN); public int BuildingsN { get; private set; }
    public ReadOnlySpan<News> News => _news.AsSpan(0, NewsN); public int NewsN { get; private set; }
    public ReadOnlySpan<KnownBugs> Bugs => _bugs.AsSpan(0, _bugsN);
    public ReadOnlySpan<Fight> Fights => _fights.AsSpan(0, _fightsN);
    public IReadOnlyList<BuildingInfo> Kinds { get; private set; } = []; public IReadOnlyList<RecipeInfo> Recipes { get; private set; } = [];

    public IReadOnlyList<(string Key, string What)> Keys => _war is null ? [] : [("Home", "the last alarm, again for the one before; without one, the fighting"), ("Backspace", "home to the ship"), ("Ctrl+F5 to F8, then F5 to F8", "remember this view and come back to it")];

    public WarSight(PlayContext c)
    {
        _c = c; if (c.War is not { } war) return; _war = war; c.Sight = this; var land = (war as IEarthed)?.Earth.Land; Map = new LandMap(land ?? new Land(war.Seed), Math.Max(war.HalfSize, land?.HalfSize ?? 0)); Look();
    }

    public bool SeenAt(float x, float z) => _war.SeenAt(x, z);

    public void OnTick(PlayContext c) { if (_war is not null) Fighting(c); }

    private void Fighting(PlayContext c)
    {
        for (var i = 0; i < _fightsN; i++) if ((_fights[i].Heat *= 0.992f) < 1) _fights[i--] = _fights[--_fightsN]; // half gone in four seconds
        foreach (ref readonly var h in c.Battle.Happenings)
        {
            if (_war.Hides(h)) continue; // Build 5 (item 14): no fight sign where nobody of ours watches the bugs
            var much = h.Kind switch { HappeningKind.Shot => h.Size < 60 ? 0.2f : 0, HappeningKind.Death => 4, HappeningKind.Hit => 0.3f, HappeningKind.Wrecked => 30, HappeningKind.Blast => 0.5f, _ => 0 }; if (much == 0) continue; float x = (float)h.X, z = (float)h.Z; var best = -1; var least = 220f * 220;
            for (var i = 0; i < _fightsN; i++) { var d = (_fights[i].X - x) * (_fights[i].X - x) + (_fights[i].Z - z) * (_fights[i].Z - z); if (d < least) { least = d; best = i; } }
            if (best < 0) { if (_fightsN == _fights.Length) continue; best = _fightsN++; _fights[best] = new Fight { X = x, Z = z, Since = c.Battle.Tick }; } ref var f = ref _fights[best]; var k = much / (f.Heat + much + 10); f.X += (x - f.X) * k; f.Z += (z - f.Z) * k; f.Heat = MathF.Min(400, f.Heat + much);
        }
    }

    private void Copy() { GroupsN = _war.CopyGroups(_groups); BuildingsN = _war.CopyBuildings(_buildings); NewsN = _war.CopyNews(_news); _bugsN = _war.CopyKnownBugs(_bugs); if (_war.SeenVersion == _version) return; _version = _war.SeenVersion; _war.Seen.CopyTo(Seen); _fresh = _freshUi = true; }
    private void Look() { Copy(); Kinds = _war.BuildingKinds; Recipes = _war.Recipes; }

    public void Update(PlayContext c, PlayInput input)
    {
        if (_war is null) return; _now += input.Dt; Copy(); if (c.Battle.Tick % 100 == 0 || Kinds.Count == 0) Look();
        if (input.Take(c.Map["ship"]) && _war.Building(_war.War.Ours, out var ship)) c.Go(new Vector2(ship.X, ship.Z), Math.Clamp(c.Camera.ViewWidthMetres, 150, 400));
        for (var k = 0; k < 4; k++) if (input.Take(Views[k])) { if (input.Ctrl) _views[k] = (c.At, c.Camera.ViewWidthMetres); else if (_views[k] is { } v) c.Go(v.At, v.Width); }
        if (!input.Pressed.Contains(c.Map["alarm"])) return; if (_now - _alarmAt > 6) _alarm = 0; _alarmAt = _now; var left = _alarm; var wide = Math.Clamp(c.Camera.ViewWidthMetres, 90, 220);
        foreach (ref readonly var n in News) if (n.Kind is NewsKind.Alarm or NewsKind.Bad && (n.X != 0 || n.Z != 0) && left-- == 0) { _alarm++; input.Take(c.Map["alarm"]); c.Go(new Vector2(n.X, n.Z), wide); return; }
        _alarm = 0; var hot = -1; for (var i = 0; i < _fightsN; i++) if (hot < 0 || _fights[i].Heat > _fights[hot].Heat) hot = i; input.Take(c.Map["alarm"]); if (hot >= 0) c.Go(new Vector2(_fights[hot].X, _fights[hot].Z), wide); else if (_war.Building(_war.War.Ours, out ship)) c.Go(new Vector2(ship.X, ship.Z), 220);
    }
    private static readonly string[] Views = ["F5", "F6", "F7", "F8"];

    public void Draw(PlayContext c, IUi ui)
    {
        if (_war is null) return; var g = c.Live.Renderer.Ground!; Map.Keep(_war); /* Build 5 (look-wire W4): where cracks glow, kept out of our influence */ g.Map.Set(Map); if (_fresh) { _fresh = false; g.Map.SetSeen(Seen); } ui.SetLand(Map, _freshUi ? Seen : null); _freshUi = false;
        // Near the ground nothing is dark: one sees what one looks at. The further out, the more the view is the map.
        var w = c.Camera.ViewWidthMetres; g.Unseen = Math.Clamp(MathF.Log(w / 1500) / MathF.Log(5), 0, 1) * 0.72f;
    }

    /// <summary>The picture was made anew: it has seen nothing yet.</summary>
    public void Again() => _fresh = true;
    public void Dispose() { Map?.Stop(); if (_c.Sight == this) _c.Sight = null; }
}
