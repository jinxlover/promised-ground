using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Places;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// Words over the war's buildings (Build 3, item 5): none until the mouse rests on a building (interface.json hover), then its name and what it is doing or
/// what is wrong; the chosen building always. Our finished buildings with a problem carry a small amber "!" with no words. Hold Alt: every label in view, as
/// before. Resting on a field of ore we found says which ore and how much is left (not while a building is in hand: its ghost says it, A3 note 15). From far away the signs take over (WarMarks).
/// Build 4 yards (the yards-look track, plan Q 3.8): resting on a belt says which way it runs, what rides it and whether it moves, has no power or is stuck; on an arm, what it takes from
/// and gives to ("From a belt of iron ore to the electric furnace") and whether it carries, waits or has no power. Worked out from the yard views, as Works.Explain says it for the colony.
/// </summary>
public sealed class WarLabels : IPlayPart
{
    private sealed class Words { public string Name = "", Doing = "", Store = "", Extra = ""; public Vector4 Ink; public long Made = -1000; public BuildingNow Was; public float Fill = -1; }
    private const float Near = 420, Far = 950, SignsFrom = 300; private const int PatchBase = 1 << 24, YardBase = 1 << 26;
    private readonly YardView[] _yards = new YardView[16]; private int _yardsN; private readonly YardThing[] _things = new YardThing[24576]; private int _thingsN; private long _yardsAt = -100; private readonly Rider[] _riding = new Rider[64];
    private int _yardSaid = -1; private long _yardSaidAt = -1000; private string _yardKey = ""; private readonly List<LabelLine> _yardLines = []; private Vector2 _yardSpot;
    private static readonly Vector4 Bone = new(0.85f, 0.83f, 0.76f, 1), Dim = new(0.55f, 0.53f, 0.48f, 1), Amber = new(0.95f, 0.52f, 0.07f, 1), Green = new(0.42f, 0.66f, 0.26f, 1), Red = new(0.95f, 0.12f, 0.06f, 1);
    private static readonly IComparer<(float Far, int At, Vector2 Where)> Nearest = Comparer<(float Far, int At, Vector2 Where)>.Create(static (x, y) => x.Far.CompareTo(y.Far));
    private readonly Dictionary<int, Words> _words = []; private readonly StoreNow[] _store = new StoreNow[16]; private readonly PatchNow[] _patches = new PatchNow[512]; private int _patchesN; private readonly List<(float Far, int At, Vector2 Where)> _seen = []; private readonly List<LabelLine> _lines = [];
    private readonly HoverRest _hover = new(InterfaceData.Now.Hover); private readonly float _nearLabel = InterfaceData.Now.Hover.NearLabel; private readonly Dictionary<int, string> _patchKeys = [];
    private Vector2 _mouse; private Vector2? _ground; private bool _alt; private float _dt; private int _patchSaid = -1; private long _patchSaidAt = -1000; private string _patchWords = "";

    public string Name => "Labels";
    public int Order => 45;
    /// <summary>The building (or PatchBase + field) whose label the mouse has called up, or -1. For the tests.</summary>
    public int Hovered => _hover.Shown;

    public WarLabels(PlayContext c) { }
    public void Update(PlayContext c, PlayInput input) { _mouse = input.OverPanel ? new Vector2(-999) : input.Mouse; _ground = input.OverPanel ? null : c.Ground(input.Mouse); _alt = input.Alt; _dt = input.Dt; }

    public void Draw(PlayContext c, IUi ui)
    {
        var w = c.Camera.ViewWidthMetres; if (c.War is not { } war || c.Sight is not { } s || w > Far || c.MapOpen || (ui as Ui)?.Project is not { } project) { _hover.Step(-1, _dt); return; }
        var middle = c.At; var reach = w * 1.1f; _seen.Clear(); if (war.Tick % 20 == 0 || _patchesN == 0) _patchesN = war.CopyPatches(_patches);
        // What the mouse is on: a building's footprint first, else the nearest place its label would stand, else a field of ore we found.
        var under = -1; var underFar = _nearLabel * _nearLabel; var onFoot = false;
        var all = s.Buildings; for (var i = 0; i < all.Length; i++)
        {
            ref readonly var b = ref all[i]; if (b.Kind >= s.Kinds.Count) continue; var k = s.Kinds[b.Kind]; if (!b.Known || k.Does.IsLine() || Vector2.DistanceSquared(new(b.X, b.Z), middle) > reach * reach) continue;
            var foot = !onFoot && _ground is { } g && Footprint.Holds(b, k, g, 0.5f); if (foot) { under = b.Number; onFoot = true; }
            if (!project(new Vector2(b.X, b.Z), (b.Ruin ? 2 : k.Height * 1.1f) + 1, out var at) || at.X < -100 || at.Y < -20 || at.X > ui.Size.X + 100 || at.Y > ui.Size.Y + 60) continue; _seen.Add(((b.Number == c.ChosenBuilding ? -1e9f : k.Does == Purpose.Headquarters ? -1e8f : 0) + Vector2.DistanceSquared(at, ui.Size / 2), i, at));
            var d = Vector2.DistanceSquared(at, _mouse); if (!onFoot && d < underFar) { underFar = d; under = b.Number; }
        }
        if (under < 0 && _ground is { } g2 && w < SignsFrom) under = YardThingAt(war, g2);
        if (under < 0 && _ground is { } m && c.Planning < 0) for (var i = 0; i < _patchesN; i++) { ref var p = ref _patches[i]; if (p.Found && Vector2.DistanceSquared(new(p.X, p.Z), m) < p.Radius * p.Radius) { under = PatchBase + p.Number; break; } }
        var shown = _hover.Step(under, _dt);

        _seen.Sort(Nearest); var fade = Math.Clamp((Far - w) / 200, 0, 1); if (_words.Count > 4000) _words.Clear();
        if (_alt) { for (var n = 0; n < _seen.Count && n < 90; n++) One(c, ui, war, s, all[_seen[n].At], _seen[n].Where, w, fade, shown, true); }
        else for (var n = 0; n < _seen.Count; n++)
        {
            ref readonly var b = ref all[_seen[n].At]; var label = b.Number == c.ChosenBuilding || b.Number == shown; if (label) { One(c, ui, war, s, b, _seen[n].Where, w, fade, shown, false); continue; }
            if (w < SignsFrom && b.Side == Side.Humans && b.Built >= 1 && !b.Ruin && b.Why != "") Pip(ui, _seen[n].Where, fade); // our finished building with a problem: "!" and no words
        }
        if (shown >= YardBase) YardWords(c, ui, war, s, shown, fade); else if (shown >= PatchBase) Patch(c, ui, war, shown - PatchBase, fade);
    }

    /// <summary>The small amber "!" the far signs use, over a building, with no words.</summary>
    private static void Pip(IUi ui, Vector2 at, float fade) { var a = fade; ui.Box(at + new Vector2(-5, -12), new Vector2(10, 13), Amber with { W = a }, 2); ui.TextAt(at + new Vector2(0, -6), "!", new Vector4(0, 0, 0, a), 12, true); }

    private void One(PlayContext c, IUi ui, IWar war, WarSight s, in BuildingNow b, Vector2 at, float w, float fade, int shown, bool alt)
    {
        var k = s.Kinds[b.Kind]; var chosen = b.Number == c.ChosenBuilding; var rested = b.Number == shown; if (!_words.TryGetValue(b.Number, out var t)) _words[b.Number] = t = new Words(); if (war.Tick - t.Made >= 10) Say(war, s, t, b, k); var part = b.HealthFull > 0 ? Math.Clamp(b.Health / b.HealthFull, 0, 1) : 1; var hurt = !b.Ruin && part < 0.97f && b.Built >= 1;
        // Called up (rested on, or chosen): everything. With Alt as before: near, everything; further off, the name, and what is wrong.
        var full = chosen || rested || alt && (w < Near || Vector2.Distance(_mouse, at) < _nearLabel); var small = k.Does is Purpose.Burrow or Purpose.Gun or Purpose.Tower; if (alt && small && !chosen && !rested && w > 260 && !hurt && b.Built >= 1) return; var lack = b.Why != "" && !b.Ruin;
        var ink = b.Ruin ? Dim : Bone; _lines.Clear(); _lines.Add(new LabelLine(t.Name, ink, 15)); if (t.Doing != "" && (full || lack)) _lines.Add(new LabelLine(t.Doing, t.Ink, 13)); if (full && t.Extra != "") _lines.Add(new LabelLine(t.Extra, Bone, 13)); if (full && t.Store != "") _lines.Add(new LabelLine(t.Store, Dim, 12));
        c.Labels.Say(Labels.Building(b.Number), at, chosen ? Labels.Chosen : lack && b.Side == Side.Humans || hurt ? Labels.Trouble : k.Does == Purpose.Headquarters ? Labels.Mission : Labels.Plain, CollectionsMarshal.AsSpan(_lines), new Vector4(b.Side == Side.Humans ? WarLook.Ours : WarLook.Theirs, 1), hurt ? part : t.Fill, fade); // v0.1.1 (A2): an ammo crate's bar is how full it is
    }

    private void Say(IWar war, WarSight s, Words t, in BuildingNow b, in BuildingInfo k)
    {
        t.Made = war.Tick; t.Was = b; var mine = b.Side == Side.Humans; t.Name = k.Shown + (b.First ? "  FIRST" : ""); t.Store = ""; t.Extra = mine ? Extra(b, k) : ""; t.Ink = Dim; t.Fill = -1;
        if (b.Ruin) { t.Name = k.Shown + (b.Closed == HoleClosed.Filled ? ", filled" : ", in ruins"); /* owed-rules review: a hole our Engineers shovelled shut */ t.Doing = mine ? "Engineers can mend it" : ""; return; } if (b.Built < 1) { t.Doing = b.Built <= 0 ? b.Why != "" ? b.Why : "Waiting for Engineers" : $"Being built, {b.Built * 100:0}%{(b.Why != "" ? ". " + b.Why : "")}"; t.Ink = Amber; return; }
        if (!mine) { t.Doing = ""; return; } // what theirs are doing nobody can read from outside
        if (b.Why != "") { t.Doing = b.Why; t.Ink = Amber; }
        else
        {
            t.Ink = Green; t.Doing = k.Does switch
            {
                Purpose.Mine => Ore(b) is { } p ? $"Digs {war.NameOf(p.Good).ToLowerInvariant()}, {Count(p.Left)} left" : "Digs", Purpose.Farm => "Grows food", Purpose.Works => b.Recipe >= 0 && b.Recipe < s.Recipes.Count ? $"Makes {s.Recipes[b.Recipe].Shown.ToLowerInvariant()}" : "Stands still", Purpose.Gun => b.CrewFull > 0 ? $"Crew {b.Crew} of {b.CrewFull}" : "", _ => "",
            }; if (b.Recipe < 0 && k.Does == Purpose.Works) t.Ink = Amber;
        }
        if (k.Does is Purpose.Mine or Purpose.Farm or Purpose.Works && b.CrewFull > 0 && b.Crew < b.CrewFull) t.Doing += $"  ({b.Crew} of {b.CrewFull} workers)";
        var n = war.CopyStore(b.Number, _store);
        if (k.Does == Purpose.Depot && b.Why == "") { var has = 0; for (var i = 0; i < n; i++) has += _store[i].Has; if (has == 0) { t.Doing = "Empty"; t.Ink = Red; } } // v0.1.1b (note 21): no "Open"
        if (k.Does == Purpose.Crate) { int has = 0, most = 0; for (var i = 0; i < n; i++) { has += _store[i].Has; most += _store[i].Most; } t.Fill = most > 0 ? Math.Clamp(has / (float)most, 0, 1) : 0; if (has == 0 && b.Why == "") { t.Doing = "Empty"; t.Ink = Red; } } // v0.1.1 (A2): its fill bar, red words when empty
        for (var i = 0; i < n; i++) { ref var g = ref _store[i]; var holder = k.Does is Purpose.Depot or Purpose.Crate; if (g.Has == 0 && (holder || g.Coming == 0 && k.Does is not Purpose.Works)) continue; if (k.Does == Purpose.Headquarters && g.Has == 0) continue; t.Store += $"{(t.Store == "" ? "" : "   ")}{war.NameOf(g.Good)} {g.Has}{(g.Coming > 0 && !holder ? $" +{g.Coming}" : "")}"; } // v0.1.1b (note 21): a supply depot or crate lists only what it holds, no "+N" on the way
    }

    /// <summary>
    /// The Build 3 lines: Engineers at work on it ("Engineers: 3 squads, 200%": how fast against one team alone), who is inside a bunker ("Bunker: 9 of 11"),
    /// and the sleepers in a hospital ("Hospital: 3 asleep"). Empty when there is nothing to say.
    /// </summary>
    public static string Extra(in BuildingNow b, in BuildingInfo k)
    {
        var s = ""; if (b.Teams > 0 && !b.Ruin && (b.Built < 1 || b.Health < b.HealthFull))
        {
            var seconds = k.Seconds * (b.Long > 0 ? MathF.Max(2, b.Long) : 1); var pace = seconds > 0 && b.Gain > 0 ? b.Gain * seconds * 100 : 0;
            s = $"Engineers: {b.Teams} {(b.Teams == 1 ? "squad" : "squads")}{(pace > 0 ? $", {pace:0}%" : "")}";
        }
        if (b.Built >= 1 && !b.Ruin) { var inside = k.Does == Purpose.Hospital ? $"{k.Shown}: {b.Inside} asleep" : b.Room > 0 ? $"{k.Shown}: {b.Inside} of {b.Room}" : ""; if (inside != "") s += (s == "" ? "" : "   ") + inside; }
        return s;
    }

    /// <summary>"Iron ore: 27,400 left of 30,000". Coal is named alone.</summary>
    public static string OreWords(string shown, Good good, int left, int full) => $"{shown}{(good is Good.Iron or Good.Copper ? " ore" : "")}: {Count(Math.Max(0, left))} left of {Count(full)}";
    private static string Count(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>The field of ore the mouse rests on: its name and what is left, in its colour.</summary>
    private void Patch(PlayContext c, IUi ui, IWar war, int number, float fade)
    {
        var i = 0; for (; i < _patchesN; i++) if (_patches[i].Number == number) break; if (i == _patchesN || (ui as Ui)?.Project is not { } project) return; ref var p = ref _patches[i];
        if (!project(new Vector2(p.X, p.Z), 2, out var at)) return; if (_patchSaid != number || war.Tick - _patchSaidAt >= 20) { _patchSaid = number; _patchSaidAt = war.Tick; _patchWords = OreWords(war.NameOf(p.Good), p.Good, p.Left, p.Full); }
        if (!_patchKeys.TryGetValue(number, out var key)) _patchKeys[number] = key = "ore " + number;
        _lines.Clear(); _lines.Add(new LabelLine(_patchWords, Bone, 14)); c.Labels.Say(key, at, Labels.Plain, CollectionsMarshal.AsSpan(_lines), new Vector4(WarLook.Of(p.Good), 1), -1, fade);
    }

    private PatchNow? Ore(in BuildingNow b) { PatchNow? best = null; var least = 1e9f; for (var i = 0; i < _patchesN; i++) { var p = _patches[i]; var d = MathF.Sqrt((p.X - b.X) * (p.X - b.X) + (p.Z - b.Z) * (p.Z - b.Z)) - p.Radius; if (d < least && d < 40) { least = d; best = p; } } return best; }
    // ---- Build 4 yards

    private static readonly string[] Ways = ["south", "east", "north", "west"]; // Order.Dir 0 +Z, 1 +X, 2 -Z, 3 -X; a yard's z runs south
    private void AskYards(IWar war)
    {
        if (war.Tick - _yardsAt < 10 && war.Tick >= _yardsAt) return; _yardsAt = war.Tick; _yardsN = war.CopyYards(_yards); _thingsN = 0;
        for (var i = 0; i < _yardsN; i++) _thingsN += war.CopyYardThings(_yards[i].Number, _things.AsSpan(_thingsN));
    }
    /// <summary>The belt or arm under a place: YardBase + its yard and cell, or -1.</summary>
    private int YardThingAt(IWar war, Vector2 at)
    {
        AskYards(war); for (var i = 0; i < _yardsN; i++)
        {
            ref var y = ref _yards[i]; if (MathF.Abs(at.X - y.X) >= y.Half || MathF.Abs(at.Y - y.Z) >= y.Half) continue; var (cx, cz) = LineDraw.CellOf(at, new Vector2(y.X - y.Half, y.Z - y.Half));
            return Thing(y.Number, cx, cz) >= 0 && cx < 2048 && cz < 2048 ? YardBase + (y.Number << 22) + cz * 2048 + cx : -1;
        }
        return -1;
    }
    private int Thing(int yard, int cx, int cz) { for (var i = 0; i < _thingsN; i++) { ref var t = ref _things[i]; if (t.Yard == yard && t.CellX == cx && t.CellZ == cz) return i; } return -1; }

    /// <summary>The words over the belt or arm the mouse rests on, made again every second.</summary>
    private void YardWords(PlayContext c, IUi ui, IWar war, WarSight s, int key, float fade)
    {
        if ((ui as Ui)?.Project is not { } project) return; var v = key - YardBase; int yard = v >> 22, cell = v & ((1 << 22) - 1), cx = cell % 2048, cz = cell / 2048; AskYards(war);
        if (_yardSaid != key || war.Tick - _yardSaidAt >= 20)
        {
            _yardSaid = key; _yardSaidAt = war.Tick; _yardKey = "yard " + key; _yardLines.Clear(); var i = Thing(yard, cx, cz); if (i < 0) return; var t = _things[i]; _yardSpot = new Vector2(t.X, t.Z);
            var belt = (uint)t.Kind < (uint)s.Kinds.Count && s.Kinds[t.Kind].Does == Purpose.Belt; var name = (uint)t.Kind < (uint)s.Kinds.Count ? s.Kinds[t.Kind].Shown : belt ? "Belt" : "Inserter";
            _yardLines.Add(new LabelLine($"{name}, {(belt ? "running" : "facing")} {Ways[t.Dir & 3]}", Bone, 15));
            if (t.Built < 1) { _yardLines.Add(new LabelLine(t.Built > 0 ? $"Being built, {t.Built * 100:0}%" : t.Short != Good.None ? $"Waiting for {war.NameOf(t.Short).ToLowerInvariant()}" : "Waiting for Engineers", Amber, 13)); } // v0.1.1 (A3 notes 16, 29): its one label says what it waits for
            else if (belt)
            {
                var goods = Goods(war, yard, t.X, t.Z, LineDraw.Cell / 2, out var riders); _yardLines.Add(new LabelLine(goods == "" ? "Empty" : "Carries " + goods, Dim, 13));
                _yardLines.Add(t.Power <= 0.01f ? new LabelLine("No power: no pole near", Amber, 13) : riders > 0 && t.Busy <= 0 ? new LabelLine("Stuck: belt ahead full", Amber, 13) : new LabelLine(t.Power < 0.99f ? $"Moving, at {t.Power * 100:0}% (too little power)" : "Moving", Green, 13));
            }
            else
            {
                var (sx, sz) = LineDraw.Step(t.Dir); _yardLines.Add(new LabelLine($"From {What(war, s, yard, cx - sx, cz - sz)} to {What(war, s, yard, cx + sx, cz + sz)}", Dim, 13));
                _yardLines.Add(t.Power <= 0.01f ? new LabelLine("No power: no pole near", Amber, 13) : t.Busy > 0 ? new LabelLine("Carrying", Green, 13) : new LabelLine("Waiting for goods", Dim, 13));
            }
        }
        if (_yardLines.Count == 0 || !project(_yardSpot, 1.5f, out var at)) return; c.Labels.Say(_yardKey, at, Labels.Plain, CollectionsMarshal.AsSpan(_yardLines), new Vector4(WarLook.Ours, 1), -1, fade);
    }

    /// <summary>"iron ore and coal": what rides a belt round a place (the goods' own names), and how many riders.</summary>
    private string Goods(IWar war, int yard, float x, float z, float r, out int riders)
    {
        riders = war.CopyRidersIn(yard, x - r, z - r, x + r, z + r, _riding); Good a = Good.None, b = Good.None; for (var i = 0; i < riders; i++) { var g = _riding[i].Good; if (a == Good.None) a = g; else if (g != a && b == Good.None) b = g; }
        return a == Good.None ? "" : b == Good.None ? war.NameOf(a).ToLowerInvariant() : $"{war.NameOf(a).ToLowerInvariant()} and {war.NameOf(b).ToLowerInvariant()}";
    }

    /// <summary>What stands on a cell, for an arm's words: "a belt of iron ore", "an inserter", "the electric furnace", "nothing".</summary>
    private string What(IWar war, WarSight s, int yard, int cx, int cz)
    {
        var i = Thing(yard, cx, cz); var y = Array.FindIndex(_yards, 0, _yardsN, q => q.Number == yard); if (y < 0) return "nothing"; var mid = LineDraw.CellMid(cx, cz, new Vector2(_yards[y].X - _yards[y].Half, _yards[y].Z - _yards[y].Half));
        if (i >= 0) { var t = _things[i]; if ((uint)t.Kind < (uint)s.Kinds.Count && s.Kinds[t.Kind].Does == Purpose.Belt) { var g = Goods(war, yard, t.X, t.Z, LineDraw.Cell / 2, out _); return g == "" ? "a belt" : "a belt of " + g; } return "an inserter"; }
        foreach (ref readonly var b in s.Buildings) if (b.Kind < s.Kinds.Count && b.Side == Side.Humans && !b.Ruin && Footprint.Holds(b, s.Kinds[b.Kind], mid, 0.1f)) return "the " + s.Kinds[b.Kind].Shown.ToLowerInvariant();
        return "nothing";
    }

    public void Dispose() { }
}
