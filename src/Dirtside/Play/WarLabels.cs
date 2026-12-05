using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>Over each of the war's buildings: what it is, whose, what it is doing, what it lacks, and a bar when it is hurt. All of it close by, only the name further off; from far away the signs take over (WarMarks).</summary>
public sealed class WarLabels : IPlayPart
{
    private sealed class Words { public string Name = "", Doing = "", Store = ""; public Vector4 Ink; public long Made = -1000; public BuildingNow Was; }
    private const float Near = 420, Far = 950; private static readonly Vector4 Bone = new(0.85f, 0.83f, 0.76f, 1), Dim = new(0.55f, 0.53f, 0.48f, 1), Amber = new(0.95f, 0.52f, 0.07f, 1), Green = new(0.42f, 0.66f, 0.26f, 1);
    private readonly Dictionary<int, Words> _words = []; private readonly StoreNow[] _store = new StoreNow[16]; private readonly PatchNow[] _patches = new PatchNow[256]; private int _patchesN; private readonly List<(float Far, int At, Vector2 Where)> _seen = []; private readonly List<LabelLine> _lines = []; private Vector2 _mouse;

    public string Name => "Labels";
    public int Order => 45;
    public WarLabels(PlayContext c) { }
    public void Update(PlayContext c, PlayInput input) => _mouse = input.OverPanel ? new Vector2(-999) : input.Mouse;

    public void Draw(PlayContext c, IUi ui)
    {
        var w = c.Camera.ViewWidthMetres; if (c.War is not { } war || c.Sight is not { } s || w > Far || c.MapOpen || (ui as Ui)?.Project is not { } project) return; var middle = c.At; var reach = w * 1.1f; _seen.Clear(); if (war.Tick % 20 == 0 || _patchesN == 0) _patchesN = war.CopyPatches(_patches);
        var all = s.Buildings; for (var i = 0; i < all.Length; i++)
        {
            ref readonly var b = ref all[i]; if (b.Kind >= s.Kinds.Count) continue; var k = s.Kinds[b.Kind]; if (!b.Known || k.Does is Purpose.Bank or Purpose.Trench || Vector2.DistanceSquared(new(b.X, b.Z), middle) > reach * reach) continue;
            if (!project(new Vector2(b.X, b.Z), (b.Ruin ? 2 : k.Height * 1.1f) + 1, out var at) || at.X < -100 || at.Y < -20 || at.X > ui.Size.X + 100 || at.Y > ui.Size.Y + 60) continue; _seen.Add(((b.Number == c.ChosenBuilding ? -1e9f : k.Does == Purpose.Headquarters ? -1e8f : 0) + Vector2.DistanceSquared(at, ui.Size / 2), i, at));
        }
        _seen.Sort(static (x, y) => x.Far.CompareTo(y.Far)); var fade = Math.Clamp((Far - w) / 200, 0, 1); if (_words.Count > 4000) _words.Clear();
        for (var n = 0; n < _seen.Count && n < 90; n++) One(c, ui, war, s, all[_seen[n].At], _seen[n].Where, w, fade);
    }

    private void One(PlayContext c, IUi ui, IWar war, WarSight s, in BuildingNow b, Vector2 at, float w, float fade)
    {
        var k = s.Kinds[b.Kind]; var chosen = b.Number == c.ChosenBuilding; if (!_words.TryGetValue(b.Number, out var t)) _words[b.Number] = t = new Words(); if (war.Tick - t.Made >= 10) Say(war, s, t, b, k); var part = b.HealthFull > 0 ? Math.Clamp(b.Health / b.HealthFull, 0, 1) : 1; var hurt = !b.Ruin && part < 0.97f && b.Built >= 1;
        // Near: everything. Further off: the name, and what is wrong.
        var full = w < Near || chosen || Vector2.Distance(_mouse, at) < 40; var small = k.Does is Purpose.Burrow or Purpose.Gun or Purpose.Tower; if (small && !chosen && w > 260 && !hurt && b.Built >= 1) return; var lack = b.Why != "" && !b.Ruin; var lines = 1 + (full && t.Doing != "" || lack ? 1 : 0) + (full && t.Store != "" ? 1 : 0);
        var ink = b.Ruin ? Dim : Bone; _lines.Clear(); _lines.Add(new LabelLine(t.Name, ink, 15)); if (lines > 1 && t.Doing != "" && (full || lack)) _lines.Add(new LabelLine(t.Doing, t.Ink, 13)); if (full && t.Store != "") _lines.Add(new LabelLine(t.Store, Dim, 12));
        c.Labels.Say(Labels.Building(b.Number), at, chosen ? Labels.Chosen : lack && b.Side == Side.Humans || hurt ? Labels.Trouble : k.Does == Purpose.Headquarters ? Labels.Mission : Labels.Plain, CollectionsMarshal.AsSpan(_lines), new Vector4(b.Side == Side.Humans ? WarLook.Ours : WarLook.Theirs, 1), hurt ? part : -1, fade);
    }

    private void Say(IWar war, WarSight s, Words t, in BuildingNow b, in BuildingInfo k)
    {
        t.Made = war.Tick; t.Was = b; var mine = b.Side == Side.Humans; t.Name = k.Shown + (b.First ? "  FIRST" : ""); t.Store = ""; t.Ink = Dim;
        if (b.Ruin) { t.Name = k.Shown + ", in ruins"; t.Doing = mine ? "Engineers can mend it" : ""; return; } if (b.Built < 1) { t.Doing = b.Built <= 0 ? b.Why != "" ? b.Why : "Waiting for Engineers" : $"Being built, {b.Built * 100:0}%{(b.Why != "" ? ". " + b.Why : "")}"; t.Ink = Amber; return; }
        if (!mine) { t.Doing = ""; return; } // what theirs are doing nobody can read from outside
        if (b.Why != "") { t.Doing = b.Why; t.Ink = Amber; }
        else
        {
            t.Ink = Green; t.Doing = k.Does switch
            {
                Purpose.Mine => Ore(b) is { } p ? $"Digs {war.NameOf(p.Good).ToLowerInvariant()}, {p.Left} left" : "Digs", Purpose.Farm => "Grows food", Purpose.Works => b.Recipe >= 0 && b.Recipe < s.Recipes.Count ? $"Makes {s.Recipes[b.Recipe].Shown.ToLowerInvariant()}" : "Stands still", Purpose.Depot => "Open", Purpose.Gun => b.CrewFull > 0 ? $"Crew {b.Crew} of {b.CrewFull}" : "", _ => "",
            }; if (b.Recipe < 0 && k.Does == Purpose.Works) t.Ink = Amber;
        }
        if (k.Does is Purpose.Mine or Purpose.Farm or Purpose.Works && b.CrewFull > 0 && b.Crew < b.CrewFull) t.Doing += $"  ({b.Crew} of {b.CrewFull} workers)";
        var n = war.CopyStore(b.Number, _store); for (var i = 0; i < n; i++) { ref var g = ref _store[i]; if (g.Has == 0 && g.Coming == 0 && k.Does is not (Purpose.Depot or Purpose.Works)) continue; if (k.Does == Purpose.Headquarters && g.Has == 0) continue; t.Store += $"{(t.Store == "" ? "" : "   ")}{war.NameOf(g.Good)} {g.Has}{(g.Coming > 0 ? $" +{g.Coming}" : "")}"; }
    }

    private PatchNow? Ore(in BuildingNow b) { PatchNow? best = null; var least = 1e9f; for (var i = 0; i < _patchesN; i++) { var p = _patches[i]; var d = MathF.Sqrt((p.X - b.X) * (p.X - b.X) + (p.Z - b.Z) * (p.Z - b.Z)) - p.Radius; if (d < least && d < 40) { least = d; best = p; } } return best; }
    public void Dispose() { }
}
