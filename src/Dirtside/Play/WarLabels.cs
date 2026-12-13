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
/// </summary>
public sealed class WarLabels : IPlayPart
{
    private sealed class Words { public string Name = "", Doing = "", Store = "", Shared = "", Extra = ""; public Vector4 Ink; public long Made = -1000; public BuildingNow Was; public float Fill = -1; }
    private const float Near = 420, Far = 950, SignsFrom = 300; private const int PatchBase = 1 << 24;
    private static readonly Vector4 Bone = new(0.85f, 0.83f, 0.76f, 1), Dim = new(0.55f, 0.53f, 0.48f, 1); private static Vector4 Amber => Palette.Warn; private static Vector4 Green => Palette.Good; private static Vector4 Red => Palette.Bad; // v0.1.2 (app): good, careful and bad from the colour set the player chose (AppLook.cs)
    private static readonly IComparer<(float Far, int At, Vector2 Where)> Nearest = Comparer<(float Far, int At, Vector2 Where)>.Create(static (x, y) => x.Far.CompareTo(y.Far));
    private readonly Dictionary<int, Words> _words = []; private readonly StoreNow[] _store = new StoreNow[16]; private readonly PatchNow[] _patches = new PatchNow[Sim.PlanetMap.MostFields]; private int _patchesN; private readonly List<(float Far, int At, Vector2 Where)> _seen = []; private readonly List<LabelLine> _lines = [];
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
        var middle = c.At; var reach = w * 1.1f; _seen.Clear(); if (c.Live.Due(war.Tick, 20) || _patchesN == 0) _patchesN = war.CopyPatches(_patches);
        // What the mouse is on: a building's footprint first, else the nearest place its label would stand, else a field of ore we found.
        var under = -1; var underFar = _nearLabel * _nearLabel; var onFoot = false;
        _me = c.Me; /* v0.2.1: "ours" is the player's side */ var all = s.Buildings; for (var i = 0; i < all.Length; i++)
        {
            ref readonly var b = ref all[i]; if (b.Kind >= s.Kinds.Count) continue; var k = s.Kinds[b.Kind]; if (!b.Known || k.Does.IsLine() || Vector2.DistanceSquared(new(b.X, b.Z), middle) > reach * reach) continue;
            var foot = !onFoot && _ground is { } g && Footprint.Holds(b, k, g, 0.5f); if (foot) { under = b.Number; onFoot = true; }
            if (!project(new Vector2(b.X, b.Z), (b.Ruin ? 2 : k.Height * 1.1f) + 1, out var at) || at.X < -100 || at.Y < -20 || at.X > ui.Size.X + 100 || at.Y > ui.Size.Y + 60) continue; _seen.Add(((b.Number == c.ChosenBuilding ? -1e9f : k.Does == Purpose.Headquarters ? -1e8f : 0) + Vector2.DistanceSquared(at, ui.Size / 2), i, at));
            var d = Vector2.DistanceSquared(at, _mouse); if (!onFoot && d < underFar) { underFar = d; under = b.Number; }
        }
        if (under < 0 && _ground is { } m && c.Planning < 0) for (var i = 0; i < _patchesN; i++) { ref var p = ref _patches[i]; if (p.Found && Vector2.DistanceSquared(new(p.X, p.Z), m) < p.Radius * p.Radius) { under = PatchBase + p.Number; break; } }
        var shown = _hover.Step(under, _dt);

        _seen.Sort(Nearest); var fade = Math.Clamp((Far - w) / 200, 0, 1); if (_words.Count > 4000) _words.Clear();
        if (_alt) { for (var n = 0; n < _seen.Count && n < 90; n++) One(c, ui, war, s, all[_seen[n].At], _seen[n].Where, w, fade, shown, true); }
        else for (var n = 0; n < _seen.Count; n++)
        {
            ref readonly var b = ref all[_seen[n].At]; var label = b.Number == c.ChosenBuilding || b.Number == shown; if (label) { One(c, ui, war, s, b, _seen[n].Where, w, fade, shown, false); continue; }
            if (w < SignsFrom && b.Side == _me && b.Built >= 1 && !b.Ruin && (b.Why != "" || b.Alight /* v0.3.5 (v035-siege, C13) */ || b.HealthFull > 0 && b.Health / b.HealthFull < Damaged)) Pip(c, ui, _seen[n].Where, fade, b); // v0.1.2 (rtsui; issue 14): a damaged one too // our finished building with a problem: "!" and no words
        }
        if (shown >= PatchBase) Patch(c, ui, war, shown - PatchBase, fade);
    }

    /// <summary>The small amber "!" the far signs use, over a building, with no words.</summary>
    private static float Damaged => InterfaceData.Now.Rts.Damaged;
    /// <summary>v0.1.8 (ui, lead's note 5): the mark says which kind of trouble at a glance: red "!" damaged; amber with a labourer, it wants hands (no crew, no carriers, no diggers);
    /// grey "II" stopped on purpose (it holds enough); amber "!" anything else (goods, a depot, a link). The hover's words say the rest.</summary>
    private static void Pip(PlayContext c, IUi ui, Vector2 at, float fade, in BuildingNow b)
    {
        if (at.Y - 14 < UiStyle.PanelsY) return; // v0.1.8 round 2 (item 11): nothing in the top bar or the strip under it
        var a = fade; var hurt = b.HealthFull > 0 && b.Health / b.HealthFull < Damaged || b.Alight && !b.Ruin; /* v0.3.5 (v035-siege, C13): burning, the red mark */ var hands = !hurt && (b.Why.StartsWith("No crew", StringComparison.Ordinal) || b.Why is "Waiting for carriers" or "Waiting for diggers");
        var back = hurt ? Red : b.Enough ? Dim : Amber; var size = hands ? new Vector2(15, 15) : new Vector2(10, 13); c.Labels.Keep(at + new Vector2(-size.X / 2, -12), size); ui.Box(at + new Vector2(-size.X / 2, -12), size, back with { W = a }, 2);
        if (hands && ui is Ui u && u.HasIcon(HandsIcon)) { u.Icon(HandsIcon, at + new Vector2(-6.5f, -11), 13, new Vector4(0, 0, 0, a)); return; }
        ui.TextAt(at + new Vector2(0, -6), b.Enough && !hurt ? "II" : "!", new Vector4(0, 0, 0, a), b.Enough && !hurt ? 10 : 12, true);
    }
    private const string HandsIcon = "card.make.labourers";

    private void One(PlayContext c, IUi ui, IWar war, WarSight s, in BuildingNow b, Vector2 at, float w, float fade, int shown, bool alt)
    {
        var k = s.Kinds[b.Kind]; var chosen = b.Number == c.ChosenBuilding; var rested = b.Number == shown; if (!_words.TryGetValue(b.Number, out var t)) _words[b.Number] = t = new Words(); if (war.Tick - t.Made >= 10) Say(war, s, t, b, k); var part = b.HealthFull > 0 ? Math.Clamp(b.Health / b.HealthFull, 0, 1) : 1; var hurt = !b.Ruin && part < Damaged && b.Built >= 1;
        // Called up (rested on, or chosen): everything. With Alt as before: near, everything; further off, the name, and what is wrong.
        var full = chosen || rested || alt && (w < Near || Vector2.Distance(_mouse, at) < _nearLabel); var small = k.Does is Purpose.Burrow or Purpose.Gun or Purpose.Tower; if (alt && small && !chosen && !rested && w > 260 && !hurt && b.Built >= 1) return; var lack = b.Why != "" && !b.Ruin;
        var ink = b.Ruin ? Dim : Bone; _lines.Clear(); _lines.Add(new LabelLine(t.Name, ink, 15)); if (hurt && part < Damaged) _lines.Add(new LabelLine("Damaged", Amber, 13)); /* v0.1.2 (rtsui; 3-hour run issue 14) */ if (b.Alight && !b.Ruin) _lines.Add(new LabelLine("Burning", Red, 13)); /* v0.3.5 (v035-siege, C13): beside the health bar */ if (t.Doing != "" && (full || lack)) _lines.Add(new LabelLine(t.Doing, t.Ink, 13)); if (full && t.Extra != "") _lines.Add(new LabelLine(t.Extra, Bone, 13)); if (full && t.Shared != "") _lines.Add(new LabelLine(t.Shared, Dim, 12)); if (full && t.Store != "") _lines.Add(new LabelLine(t.Store, Dim, 12)); /* v0.1.8 round 2 (item 6): the linked stores and its own goods on lines of their own */
        c.Labels.Say(Labels.Building(b.Number), at, chosen ? Labels.Chosen : lack && b.Side == _me || hurt || b.Alight && !b.Ruin /* v0.3.5 (v035-siege, C13) */ ? Labels.Trouble : k.Does == Purpose.Headquarters ? Labels.Mission : Labels.Plain, CollectionsMarshal.AsSpan(_lines), new Vector4(b.Side == _me ? WarLook.Ours : WarLook.Theirs, 1), hurt ? part : t.Fill, fade); // v0.1.1 (A2): an ammo crate's bar is how full it is
    }

    private Side _me = Side.Humans;
    private void Say(IWar war, WarSight s, Words t, in BuildingNow b, in BuildingInfo k)
    {
        t.Made = war.Tick; t.Was = b; var mine = b.Side == _me; t.Name = k.Shown; t.Store = ""; t.Shared = ""; t.Extra = mine ? Extra(b, k) : ""; t.Ink = Dim; t.Fill = -1;
        if (b.Ruin) { t.Name = k.Shown + (b.Closed == HoleClosed.Filled ? ", filled" : ", in ruins"); /* owed-rules review: a hole our Engineers shovelled shut */ t.Doing = mine && _me == Side.Humans && b.Closed != HoleClosed.Filled ? RuinWords : ""; return; } // v0.3.4 (v034-hand for v034-hive, B15): a ruin stays until labourers clear it; nothing mends a ruin
        if (b.Built < 1)
        {
            // v0.3.4 (v034-hand, B20): our own site says about how long is left at the pace it grows now, and its bar shows how far it is ("Being grown" for the bug player's own); theirs no time.
            t.Doing = b.Built <= 0 && b.Gain <= 0 ? b.Why != "" ? b.Why : b.Side == Side.Bugs ? BugNames.Shown("label.waiting", "Waiting for builder bugs") /* v0.2.1: the bugs' own grow only by builder bugs */ : "Waiting for Engineers"
                : $"{(b.Side == Side.Bugs ? BugNames.Shown("label.growing", "Being grown") : "Being built")}, {WarBar.Done(b.Built)}%{(mine ? Left(b.Built, b.Gain) : "")}{(b.Why != "" ? ". " + b.Why : "")}";
            t.Ink = Amber; if (mine && b.Built > 0) t.Fill = Math.Clamp(b.Built, 0, 1); return;
        }
        if (k.Does == Purpose.Pile) { var held = 0; var m = war.CopyStore(b.Number, _store); for (var i = 0; i < m; i++) held += _store[i].Has; t.Name = $"{k.Shown} {held}"; t.Doing = ""; return; } // v0.1.2 (economy W1, B1 2.5): goods on the ground, "Iron 10"
        if (!mine) { t.Doing = ""; return; } // what theirs are doing nobody can read from outside
        if (b.Why != "") { t.Doing = b.Why; t.Ink = b.Enough ? Dim : Amber; /* v0.1.8 (ui): stopped on purpose is grey, as its "II" mark */ }
        else
        {
            t.Ink = Green; t.Doing = k.Does switch
            {
                Purpose.Mine => Ore(b) is { } p ? $"Digs {war.NameOf(p.Good).ToLowerInvariant()}, {Count(p.Left)} left" : "Digs", Purpose.Farm => "Grows food", Purpose.Works => b.Recipe >= 0 && b.Recipe < s.Recipes.Count ? $"Makes {s.Recipes[b.Recipe].Shown.ToLowerInvariant()}" : "Stopped", Purpose.Gun or Purpose.SkyGun or Purpose.GunNest /* v0.3.4 (v034-sky) */ => b.CrewFull > 0 ? $"Crew {b.Crew} of {b.CrewFull}" : "", Purpose.Post => $"Hears {war.PostHears / 1000:0.#} km", _ => "",
            }; if (b.Recipe < 0 && k.Does == Purpose.Works) t.Ink = Amber;
        }
        if (k.Does is Purpose.Mine or Purpose.Farm or Purpose.Works && b.Why == "" && !b.Enough && b.CrewFull > 0 && b.Crew < b.CrewFull) t.Doing += $"  ({b.Crew} of {b.CrewFull} labourers)"; // v0.1.8 (ui, items 3, 4): only beside a working line; a reason ("No crew (0 of 4)", "Stopped, ...") says it already or needs no count
        var n = war.CopyStore(b.Number, _store);
        if (k.Does == Purpose.Depot && b.Why == "") { var has = 0; for (var i = 0; i < n; i++) has += _store[i].Has; if (has == 0) { t.Doing = "Empty"; t.Ink = Red; } } // v0.1.1b (note 21): no "Open"
        if (k.Does is Purpose.Crate or Purpose.Magazine /* v0.3.4 (v034-stores): a Magazine too */) { int has = 0, most = 0; for (var i = 0; i < n; i++) { has += _store[i].Has; most += _store[i].Most; } t.Fill = most > 0 ? Math.Clamp(has / (float)most, 0, 1) : 0; if (has == 0 && b.Why == "") { t.Doing = "Empty"; t.Ink = Red; } } // v0.1.1 (A2): its fill bar, red words when empty
        var shared = ""; for (var i = 0; i < n; i++) { ref var g = ref _store[i]; var holder = k.Does is Purpose.Depot or Purpose.Crate or Purpose.Magazine; if (g.Has == 0 && (holder || g.Coming == 0 && k.Does is not Purpose.Works)) continue; if (k.Does == Purpose.Headquarters && g.Has == 0) continue; var one = $"{war.NameOf(g.Good)} {g.Has}{(g.Coming > 0 && !holder ? $" ({g.Coming} coming)" : "")}"; /* v0.1.8 round 2 (item 6): not a bare "+58" */ if (g.Shared) shared += (shared == "" ? "" : "   ") + one; else t.Store += (t.Store == "" ? "" : "   ") + one; } // v0.1.1b (note 21): a supply depot or crate lists only what it holds, no "+N" on the way
        if (t.Store != "") t.Store = "Holds: " + t.Store; // v0.1.3 (playtest #16): this building's own goods, plainly not the top bar's count
        if (shared != "") t.Shared = "All linked stores: " + shared; // v0.1.8 (ui, item 23): pooled goods are every linked store's together, and the label says so; round 2 (item 6): on its own line, not joined to "Holds:"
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

    /// <summary>v0.3.4 (v034-hand for v034-hive, B15): what our ruin's label says.</summary>
    public const string RuinWords = "Labourers can clear it";

    /// <summary>v0.3.4 (v034-hand, B20): ", about 35 s" (under a minute, up to the next 5 s) or ", about 3 min" for a site built so far that grows gain of its whole a second; "" when nothing
    /// works on it. Kept once made, so no new words a frame.</summary>
    public static string Left(float built, float gain)
    {
        if (gain <= 1e-6f || built >= 1 || !float.IsFinite(gain)) return ""; var s = (1 - Math.Clamp(built, 0, 1)) / gain;
        var key = s < 60 ? Math.Max(5, (int)MathF.Ceiling(s / 5) * 5) : 1000 + Math.Min(999, (int)MathF.Round(s / 60));
        lock (LeftSaid) { if (LeftSaid.TryGetValue(key, out var w)) return w; return LeftSaid[key] = key < 1000 ? $", about {key} s" : $", about {key - 1000} min"; }
    }
    private static readonly Dictionary<int, string> LeftSaid = [];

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
    public void Dispose() { }
}
