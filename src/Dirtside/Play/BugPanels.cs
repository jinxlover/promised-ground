using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.2.1 (track v021-bugui): the bug player's panels, drawn by <see cref="WarPanels"/> in a war played as the bugs.
/// The place panel: the Great Comb or a colony's Burrow chosen: its bugs and room, its households and buildings, the households waiting to be raised (a click takes one back; nothing was
/// paid yet), and a tile for each shell a new household may be raised in, with a "Mixed" tile and, once Tapers are known, the Taper household switch; each tile is the household's
/// card with its price. Any other building of ours: its health, how far it has grown, and Take back. The swarm panel (where Supply is for the humans): the Hive at a glance
/// (<see cref="IBugWar.BugSummary"/>), the stores, and every place with a button that looks at it.
/// Everything shown is asked of <see cref="IWar"/> and <see cref="IBugWar"/>; every button gives an <see cref="Order"/>; the rules say why not (<see cref="IBugWar.BugWhy"/>, told by BugHands).
/// </summary>
public sealed partial class BugPanels
{
    private const float Wide = 400;
    private readonly PlaceNow[] _places = new PlaceNow[256]; private readonly ShellPick[] _shells = new ShellPick[32]; private readonly QueueNow[] _queue = new QueueNow[32]; private readonly LessonNow[] _lessons = new LessonNow[32];
    private readonly StockNow[] _stock = new StockNow[16]; private int _placesN, _shellsN, _lessonsN; private long _asked = -100; private bool _fire;
    private readonly CostCard.Stock _have = new();
    /// <summary>v0.3.4 (v034-hand, B29): set by WarPanels before the place panel: the build letter pressed this frame (its tile index, -1 none), Shift with it, and whether the letters are
    /// on (the Great Comb or a Burrow alone in hand). Shift (letter or click) on a raise tile raises five, as the ship's tiles queue five.</summary>
    public int KeyTile { get; set; } = -1; public bool KeyShift { get; set; } public bool Letters { get; set; }
    private int _times = 1;
    private static readonly Dictionary<(int, int), string> _beadles = []; private readonly Dictionary<string, string> _lines = [];

    private static readonly Dictionary<(int, int), string> _chrisms = [];
    /// <summary>v0.3.1 (v031-medbug): "Chrisms 5, 2 coming" (the bugs' words; "Medbugs" behind them), made once for each pair.</summary>
    public static string Chrisms(int with, int coming)
    {
        lock (_chrisms)
        {
            if (_chrisms.TryGetValue((with, coming), out var s)) return s; var word = BugUi.Word("count.chrisms", "Medbugs");
            return _chrisms[(with, coming)] = coming > 0 ? $"{word} {with}, {coming} {BugUi.Word("count.coming", "Coming").ToLowerInvariant()}" : $"{word} {with}";
        }
    }

    /// <summary>"Beadles 2, 1 coming" (the bugs' words), made once for each pair.</summary>
    public static string Beadles(int with, int coming)
    {
        lock (_beadles)
        {
            if (_beadles.TryGetValue((with, coming), out var s)) return s; var word = BugUi.Word("count.beadles", "Beadles");
            return _beadles[(with, coming)] = coming > 0 ? $"{word} {with}, {coming} {BugUi.Word("count.coming", "Coming").ToLowerInvariant()}" : $"{word} {with}";
        }
    }

    private static readonly Dictionary<int, string> _joining = [];
    /// <summary>v0.3.1 (v031-regroup): "Joining 23" (the bugs' words): a weak household's bugs walking in to the one in hand, made once for each number.</summary>
    public static string Joining(int n)
    {
        lock (_joining) { if (_joining.TryGetValue(n, out var s)) return s; return _joining[n] = $"{BugUi.Word("count.joining", "Joining")} {n.ToString(CultureInfo.InvariantCulture)}"; }
    }

    private void Ask(IWar w)
    {
        if (w.Tick - _asked < 10 && w.Tick >= _asked) return; _asked = w.Tick; _have.Refresh(w, Side.Bugs);
        if (w is not IBugWar b) { _placesN = _shellsN = _lessonsN = 0; return; }
        _placesN = b.CopyPlaces(_places); _shellsN = b.CopyNestShells(_shells); _lessonsN = b.CopyLessons(_lessons);
    }

    /// <summary>The make that raises a household (war.json makes "nest"), or null.</summary>
    public static MakeInfo? NestMake(IWar w) { foreach (var m in w.Makes) if (m.Side == Side.Bugs && m.Made == Made.Nest) return m; return null; }
    /// <summary>Tapers (the lesson "flame") are known: a household may be raised to carry flame.</summary>
    private bool FlameKnown() { for (var i = 0; i < _lessonsN; i++) if (_lessons[i].Name == "flame") return _lessons[i].Known; return false; }

    /// <summary>A building of the Hive's in hand. True when it drew a panel.</summary>
    public void Building(PlayContext c, IUi ui, Vector2 at, IWar w, in BuildingNow b, in BuildingInfo k)
    {
        Ask(w); var title = BugUi.Building(k.Name, k.Shown);
        if (!ui.Panel("building", title, at, new Vector2(Wide, MathF.Max(160, ui.Size.Y - 290 - at.Y)), false)) { ui.EndPanel(); return; }
        if (b.Ruin) ui.Text(Line("ruin", "In ruins"), Palette.Warn, 14);
        else if (b.Built < 1) ui.Text($"{Line("growing", "Growing")}: {WarBar.Done(b.Built)}%{WarLabels.Left(b.Built, b.Gain)}{(b.Why != "" ? ". " + b.Why : "")}", Palette.Warn, 14); // v0.3.4 (v034-hand, B20): about how long is left
        else if (b.Why != "") ui.Text(b.Why, Palette.Warn, 14);
        if (b.HealthFull > 0) ui.Text(Health(b), Ui.Bone, 14);
        var place = -1; for (var i = 0; i < _placesN; i++) if (_places[i].Building == b.Number) place = i;
        if (place >= 0 && !b.Ruin && b.Built >= 1) Place(c, ui, w, b, _places[place]);
        WorkLines(c, ui, w, b, k); // v0.3.3 (contract; v033-ages): a grown work's own lines (BugPanelsV033.cs)
        if (k.CanBuild && k.Does is not (Purpose.Headquarters or Purpose.BugHole or Purpose.Growth /* v0.3.3 (contract; v033-ages): a grown work is never taken back */) && (k.Does != Purpose.Warren || b.Housing) /* v0.3.4 (contract; v034-hive): only a warren grown as housing */) // only what the player grows (warrens are the land's, not taken back)
        {
            ui.Space(4); ui.Call("building.remove");
            if (ui.Button(BugUi.Word("button.remove", "Take back"), 140)) { c.Battle.Give(new Order(OrderKind.Remove, b.Number)); c.Deeds.Did("remove"); BugHands.Told(c); if (b.Built < 1) c.ChosenBuilding = -1; }
            ui.Text(b.Built < 1 ? Line("refund.all", "Not grown yet: all back") : Line("refund.part", "Grown: part back") /* v0.3.4 (v034-hand, B22): the share is hive.json bugPlayer.takeBack; no number, the guest has no data */, Ui.Dim, 13);
        }
        ui.EndPanel();
    }

    private string Health(in BuildingNow b) => $"{Line("health", "Health")} {b.Health / b.HealthFull * 100:0}%";
    /// <summary>One of the panel's own words (bug_names.json "panel.x"), kept once read.</summary>
    private string Line(string key, string usual) { if (!_lines.TryGetValue(key, out var s)) _lines[key] = s = BugUi.Word("panel." + key, usual); return s; }

    /// <summary>The Great Comb or a colony: its bugs and room, households, buildings, the raise queue and the shells.</summary>
    private void Place(PlayContext c, IUi ui, IWar w, in BuildingNow b, in PlaceNow p)
    {
        ui.Text($"{BugUi.Word("count.bugs", "Bugs")} {p.Bugs} / {p.Room}    {BugUi.Word("count.nests", "Households")} {p.Nests}", p.Bugs >= p.Room && p.Room > 0 ? Palette.Warn : Ui.Bone, 14);
        var has = ""; void Add(int number, string kind) { if (number >= 0 && w.Building(number, out var one) && (uint)one.Kind < (uint)w.BuildingKinds.Count) has += (has == "" ? "" : ", ") + BugUi.Building(kind, w.BuildingKinds[one.Kind].Shown); }
        Add(p.Pit, "hive_pit"); Add(p.Tower, "psy_tower"); Add(p.Garden, "hive_garden"); Add(p.Garden2, "hive_garden"); if (has != "") ui.Text(has, Ui.Dim, 13);
        if (!p.Awake) ui.Text(Line("asleep", "Asleep"), Ui.Dim, 13);
        PlaceLines(c, ui, w, b, p); // v0.3.3 (contract): v033-ages the Great Comb's growth; v033-hill its Vergers (BugPanelsV033.cs)
        PlaceLines034(c, ui, w, b, p); // v0.3.4 (contract; v034-hive: Play/BugPanelsV034.cs): warrens and their room, its Cistern and Listening floor
        if (NestMake(w) is not { } nest) return;
        ui.Space(4); ui.Text(Line("raise", "Raise a household"), Ui.Bone, 15);
        var room = ui is Ui u0 ? u0.Room : Wide - 20; var across = Math.Max(1, (int)((room + 7) / (UiStyle.Tile + 7))); var tile = MathF.Max(UiStyle.Tile, (room - (across - 1) * 7) / across);
        var off = nest.Why != "" ? nest.Why : null; var n = 0; var means = nest.Means;
        bool Tile(string picture, string label, int x)
        {
            var keyed = Keyed(n, off); if (n++ % across != 0) ui.SameLine(); ui.Call(x == 0 ? "raise.mixed" : "raise." + label.ToLowerInvariant().Replace(' ', '_'));
            if (ui is not Ui u) return ui.Tile(picture, label, tile, off) || keyed;
            var clicked = u.Tile(picture, label, tile, off, nest.Cost, _have.Have); LetterOn(ui, u.LastTile, n - 1); if (u.LastHover) u.Card(picture, label, means, nest.Cost, nest.Seconds, _have.Have, 0, off); _times = clicked && u.Shift || keyed && KeyShift ? Many(c) : 1; return clicked || keyed;
        }
        if (Tile(CostCard.MakePicture(nest.Name), BugUi.Word("button.mixed", "Mixed"), 0)) Raise(c, b.Number, nest, 0);
        for (var i = 0; i < _shellsN; i++) { var s = _shells[i]; if (Tile("shell." + s.Name, BugUi.Shell(s.Name, s.Shown), s.Number + 1)) Raise(c, b.Number, nest, s.Number + 1); }
        // v0.3.3 (contract): a Verger household at the Great Comb once "hill" is known (v033-hill); a flight of Mourners at any place once "sky" is known (v033-bomber). Each its own make,
        // its own card and price; the rules refuse with their words (BugWhy) where it can't be raised.
        for (var kind = 2; kind <= 4; kind++) // v0.3.10 (v0310-rocket-bug): 4, a Rocket bug household at the Great Comb; no lesson, the rules say when a Hearth is missing
        {
            if (NestKindMake(w, kind) is not { } km || kind < 4 && !Known(kind == 2 ? "hill" : "sky") || kind != 3 && !(b.Kind >= 0 && b.Kind < w.BuildingKinds.Count && w.BuildingKinds[b.Kind].Name == "hive")) continue;
            var koff = km.Why != "" ? km.Why : null; var keyed = Keyed(n, koff); if (n++ % across != 0) ui.SameLine(); var label = kind == 4 ? BugUi.Word("button.snuffer", "Snuffer") : BugUi.Word(kind == 2 ? "button.verger" : "button.flight", kind == 2 ? "Verger" : "Mourners"); ui.Call(kind switch { 2 => "raise.verger", 4 => "raise.snuffer", _ => "raise.flight" });
            var clicked = (ui is Ui uk ? uk.Tile(CostCard.MakePicture(km.Name), label, tile, koff, km.Cost, _have.Have) : ui.Tile(CostCard.MakePicture(km.Name), label, tile, koff)) || keyed; if (ui is Ui ul) LetterOn(ui, ul.LastTile, n - 1); // v0.3.4 (v034-hand, B29)
            if (ui is Ui uh && uh.LastHover) uh.Card(CostCard.MakePicture(km.Name), label, km.Means, km.Cost, km.Seconds, _have.Have, 0, koff);
            if (clicked) { c.Battle.Give(new Order(OrderKind.Make, b.Number, 0, 0, kind, 0, km.Number)); c.Deeds.Did(kind switch { 2 => "make verger", 4 => "make snuffer", _ => "make flight" }); BugHands.Told(c); }
        }
        if (FlameKnown()) { ui.Call("raise.fire"); ui.Toggle(BugUi.Word("button.fire", "Taper household"), ref _fire); } else _fire = false;
        var q = w.CopyQueue(b.Number, _queue); var shown = 0; var word = BugUi.Word("place.nest", "Household"); var verger = BugUi.Word("place.verger", "Verger household"); var flight = BugUi.Word("place.flight", "Flight"); var snuffer = BugUi.Word("place.snuffer", "Snuffer household");
        for (var i = 0; i < q; i++)
        {
            var e = _queue[i]; ui.Call($"queue.nest.{shown++}"); var said = e.Nest switch { 2 => verger, 3 => flight, 4 => snuffer, _ => word }; // v0.3.3 (contract): the household asked for
            if (ui.Button($"{said}{(e.Part > 0 ? $"  {e.Part * 100:0}%" : "")}{(e.Why != "" ? "  (" + e.Why + ")" : "")}   x", Wide - 28)) { c.Battle.Give(new Order(OrderKind.Unmake, b.Number, What: i)); c.Deeds.Did("unmake"); BugHands.Told(c); }
        }
    }

    /// <summary>v0.3.4 (v034-hand, B29): the build letter of tile i was pressed (and it can be had).</summary>
    private bool Keyed(int i, string? off) => Letters && i == KeyTile && off is null;
    /// <summary>v0.3.4 (v034-hand, B29): the tile's letter in its corner while the letters are on.</summary>
    private void LetterOn(IUi ui, UiPlace spot, int i) { if (Letters && (uint)i < (uint)WarBar.Letters.Length) ui.TextAt(spot.At + new Vector2(5, 3), WarBar.Letters[i], Ui.Glow, 12); }
    /// <summary>Shift: builders.queueMany (5) at once, as the ship's tiles.</summary>
    private static int Many(PlayContext c) => Math.Max(1, c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Builders.QueueMany : 5);

    private void Raise(PlayContext c, int place, in MakeInfo nest, int shell)
    {
        var times = _times; _times = 1; for (var t = 0; t < times; t++) c.Battle.Give(new Order(OrderKind.Make, place, shell, 0, _fire ? 1 : 0, 0, nest.Number)); c.Deeds.Did("make nest"); BugHands.Told(c);
    }

    /// <summary>The swarm panel: the Hive at a glance, the stores, the lesson being learnt, and every place (a click looks at it and takes it in hand).</summary>
    public void Swarm(PlayContext c, IUi ui, Vector2 at, IWar w)
    {
        Ask(w); if (w is not IBugWar b) return;
        if (ui.Panel("supply", BugUi.Word("panel.swarm", "The swarm"), at, new Vector2(Wide, MathF.Max(160, ui.Size.Y - 290 - at.Y)), false))
        {
            var s = b.BugSummary;
            ui.Text($"{BugUi.Word("count.nests", "Households")} {s.Nests}    {BugUi.Word("count.bugs", "Bugs")} {s.Bugs}", Ui.Bone, 14);
            ui.Text(Beadles(s.Psybugs, s.Coming), Ui.Bone, 14);
            if (s.Bare > 0) ui.Text($"{BugUi.Word("count.bare", "Out of reach")} {s.Bare}", Palette.Bad, 14);
            if (s.Cut > 0) ui.Text($"{BugUi.Word("count.cut", "Cut off")} {s.Cut}", Palette.Bad, 14);
            if (s.Wild > 0) ui.Text($"{BugUi.Word("count.wild", "Gone wild")} {s.Wild}", Palette.Warn, 14);
            ui.Text($"{BugUi.Word("count.places", "Places")} {s.Places}    {BugUi.Word("count.towers", "Combs")} {s.Towers}", Ui.Bone, 14);
            ui.Text($"{BugUi.Word("count.points", "Points")} {s.Points}", Ui.Glow, 14);
            if (s.Learning >= 0) for (var i = 0; i < _lessonsN; i++) if (_lessons[i].Index == s.Learning) ui.Text($"{BugUi.Word("lessonwhy.2", "Learning")}: {BugUi.Lesson(_lessons[i].Name, _lessons[i].Shown)} {s.Part * 100:0}%", Ui.Bone, 14);
            if (!s.ShipKnown) ui.Text(Line("ship.unknown", "The ship has not been seen"), Ui.Dim, 13);
            if (s.HiveFound) ui.Text(Line("hive.found", "The men have found the Great Comb"), Palette.Warn, 13);
            SwarmLines(c, ui, w, s); // v0.3.3 (contract): v033-ages the growth; v033-bomber the Mourners (BugPanelsV033.cs)
            ui.Space(4); var n = w.CopyStocks(Side.Bugs, _stock); var line = "";
            for (var i = 0; i < n; i++) { ref var g = ref _stock[i]; if (g.Has <= 0 && g.Ready <= 0) continue; line += (line == "" ? "" : "   ") + $"{BugUi.Good(w, g.Good)} {Math.Max(g.Ready, g.Has).ToString(CultureInfo.InvariantCulture)}"; }
            if (line != "") ui.Text(line, Ui.Bone, 14);
            ui.Space(4); var kinds = w.BuildingKinds;
            for (var i = 0; i < _placesN; i++)
            {
                ref var p = ref _places[i]; if (p.State == 2) continue; var name = p.Building >= 0 && w.Building(p.Building, out var pb) && (uint)pb.Kind < (uint)kinds.Count ? BugUi.Building(kinds[pb.Kind].Name, kinds[pb.Kind].Shown) : Line("place.going", "A colony on its way");
                ui.Call($"swarm.place.{i}");
                if (ui.Button($"{name}: {p.Bugs} / {p.Room}", Wide - 28)) { c.Jump(new Vector2(p.X, p.Z), 0); if (p.Building >= 0) c.ChosenBuilding = p.Building; c.Deeds.Did("swarm place"); }
            }
        }
        ui.EndPanel();
    }
}
