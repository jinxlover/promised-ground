using System.Numerics;
using Dirtside.Ground;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>A place where shots and deaths have been lately.</summary>
public struct Fight { public float X, Z, Heat; public long Since; }

/// <summary>
/// What our side knows of the planet, for the map and the markers: which land somebody has seen, where bugs were last seen, and where there is fighting.
/// Worked out from what the rules show, a few times a second; it never decides anything. <see cref="Seen"/> and <see cref="Bugs"/> are what a save has to keep.
/// Also the land's map itself, and the keys that find things.
/// </summary>
public sealed class WarSight : IPlayPart
{
    private const int Side = IWar.SeenSide;
    private readonly IWar _war = null!; private readonly PlayContext _c; private readonly KnownBugs[] _bugs = new KnownBugs[512]; private int _bugsN, _version = -1; private readonly Fight[] _fights = new Fight[24]; private int _fightsN; private bool _fresh = true;
    private readonly GroupInfo[] _groups = new GroupInfo[512]; private readonly BuildingNow[] _buildings = new BuildingNow[IWar.MostBuildings + 64]; private float _now;

    public string Name => "Finding";
    public int Order => 5;
    /// <summary>The land as a picture.</summary>
    public LandMap Map { get; } = null!;
    public double Half => Map.Half;
    /// <summary>256 x 256 squares, north edge first: 0 nobody has been near, 255 seen.</summary>
    public byte[] Seen { get; } = new byte[Side * Side];
    /// <summary>The groups as they are now, and buildings; asked for once a frame for everybody.</summary>
    public ReadOnlySpan<GroupInfo> Groups => _groups.AsSpan(0, GroupsN); public int GroupsN { get; private set; }
    public ReadOnlySpan<BuildingNow> Buildings => _buildings.AsSpan(0, BuildingsN); public int BuildingsN { get; private set; }
    public ReadOnlySpan<KnownBugs> Bugs => _bugs.AsSpan(0, _bugsN);
    public ReadOnlySpan<Fight> Fights => _fights.AsSpan(0, _fightsN);
    public IReadOnlyList<BuildingInfo> Kinds { get; private set; } = []; public IReadOnlyList<RecipeInfo> Recipes { get; private set; } = [];


    public WarSight(PlayContext c)
    {
        _c = c; if (c.War is not { } war) return; _war = war; c.Sight = this; var land = (war as IEarthed)?.Earth.Land; Map = new LandMap(land ?? new Land(war.Seed), Math.Max(war.HalfSize, land?.HalfSize ?? 0)); Look();
    }

    public bool SeenAt(float x, float z) => _war.SeenAt(x, z);

    public void OnTick(PlayContext c) { if (_war is not null) Fighting(c); }

    private float _fade = 0.992f, _fadeOf = -1;
    private void Fighting(PlayContext c)
    {
        var half = InterfaceData.Now.SmallMap.FightHalf; if (half != _fadeOf) { _fadeOf = half; _fade = half > 0 ? MathF.Pow(0.5f, 1f / (half * ISimView.TicksPerSecond)) : 0.992f; } // v0.3.2 (playtest, item 7e): half gone in interface.json smallMap.fightHalf seconds of war (was four), so a raid's mark is still there when someone looks
        var fade = c.Live.Span > 1 ? MathF.Pow(_fade, Math.Clamp(c.Live.Span, 1, 64)) : _fade; // v0.3.3 (v033-perf 4a): a 2x/4x batch fades by all its ticks
        for (var i = 0; i < _fightsN; i++) if ((_fights[i].Heat *= fade) < 1) _fights[i--] = _fights[--_fightsN];
        foreach (ref readonly var h in c.Battle.Happenings)
        {
            if (_war.Hides(h)) continue; // Build 5 (item 14): no fight sign where nobody of ours watches the bugs
            var much = h.Kind switch { HappeningKind.Shot => h.Size < 60 ? 0.2f : 0, HappeningKind.Death => 4, HappeningKind.Hit => 0.3f, HappeningKind.Wrecked => 30, HappeningKind.Blast => 0.5f, _ => 0 }; if (much == 0) continue; float x = (float)h.X, z = (float)h.Z; var best = -1; var least = 220f * 220;
            for (var i = 0; i < _fightsN; i++) { var d = (_fights[i].X - x) * (_fights[i].X - x) + (_fights[i].Z - z) * (_fights[i].Z - z); if (d < least) { least = d; best = i; } }
            if (best < 0) { if (_fightsN == _fights.Length) continue; best = _fightsN++; _fights[best] = new Fight { X = x, Z = z, Since = c.Battle.Tick }; } ref var f = ref _fights[best]; var k = much / (f.Heat + much + 10); f.X += (x - f.X) * k; f.Z += (z - f.Z) * k; f.Heat = MathF.Min(400, f.Heat + much);
        }
    }

    private void Copy() { GroupsN = _war.CopyGroups(_groups); BuildingsN = _war.CopyBuildings(_buildings); _bugsN = _war.CopyKnownBugs(_bugs); if (_war.SeenVersion == _version) return; _version = _war.SeenVersion; _war.Seen.CopyTo(Seen); _fresh = true; }
    private void Look() { Copy(); Kinds = _war.BuildingKinds; Recipes = _war.Recipes; }

    public void Update(PlayContext c, PlayInput input)
    {
        if (_war is null) return; _now += input.Dt; Copy(); if (c.Live.Due(c.Battle.Tick, 100) /* v0.3.11 (frame): a picture tick may cover several */ || Kinds.Count == 0) Look();
        // v0.1.2 (rtsui): the Headquarters key (it also opens the ship's panel) and the camera spots (deeds, kept with the war) moved to the commands (CommandsCamera.cs).
    }

    public void Draw(PlayContext c, IUi ui)
    {
        if (_war is null) return; var g = c.Live.Renderer.Ground!; Map.Keep(_war); /* Build 5 (look-wire W4): where cracks glow, kept out of our influence */ g.Map.Set(Map); if (_fresh) { _fresh = false; _shadeVersion = -2; } ui.SetLand(Map, null);
        // Near the ground nothing is dark: one sees what one looks at. The further out, the more the view is the map.
        // v0.1.2 (rtsui; B13 gap 42): at every zoom, land never seen is dark, land seen before but watched by nobody now is lightly dimmed, land in sight now is clear.
        g.Unseen = Shading.Unseen; if (_now >= _shadeAt || _shadeVersion != _version) { _shadeAt = _now + MathF.Max(0.1f, Shading.Every); _shadeVersion = _version; Shade(); g.Map.SetSeen(_shade); _shadeUi = true; }
        if (_shadeUi) { _shadeUi = false; ui.SetLand(Map, _shade); }
    }

    // ---- v0.1.2 (rtsui; B13 gap 42): seen before against in sight now
    private readonly byte[] _shade = new byte[Side * Side]; private float _shadeAt; private int _shadeVersion = -2; private bool _shadeUi;
    private static SightLook Shading => InterfaceData.Now.Sight;
    /// <summary>The ground's and the map's darkening from what was ever seen and what is watched now: never seen 0 (dark), seen before a share of it (a light dimming), watched 255.</summary>
    private void Shade() => ShadeInto(Seen, _shade, (float)Half, _watched ??= _war.WatchedAt, Shading);
    private Func<float, float, bool>? _watched;
    /// <summary>The same, for the checks: seen (0..255 a square, rows from the lowest z) and who watches what now, into shade. No garbage.</summary>
    public static void ShadeInto(ReadOnlySpan<byte> seen, Span<byte> shade, float half, Func<float, float, bool> watched, SightLook look)
    {
        var keep = Math.Clamp(1 - look.SeenBefore / MathF.Max(0.01f, look.Unseen), 0, 1); var step = 2 * half / Side;
        for (var j = 0; j < Side; j++) for (var i = 0; i < Side; i++) { var k = j * Side + i; var v = seen[k]; shade[k] = v == 0 ? (byte)0 : watched(-half + (i + 0.5f) * step, -half + (j + 0.5f) * step) ? (byte)255 : (byte)(v * keep); }
    }

    /// <summary>The picture was made anew: it has seen nothing yet.</summary>
    public void Again() => _fresh = true;
    public void Dispose() { Map?.Stop(); if (_c.Sight == this) _c.Sight = null; }
}
