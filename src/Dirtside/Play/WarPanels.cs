using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The war's panels: the building in hand (the headquarters with its two lines, a works and what it makes, a depot and its supply), and beside them research, supply over the
/// whole side. Everything shown is asked of <see cref="IWar"/>; every button gives an <see cref="Order"/>. What can't be done now is grey and says why, with the count where a limit bites.
/// </summary>
public sealed class WarPanels : IPlayPart
{
    private const float Wide = 400; private static Vector4 Green => Palette.Good; private static Vector4 Amber => Palette.Warn; private static Vector4 Red => Palette.Bad; // v0.1.2 (app): good, careful and bad from the colour set the player chose (AppLook.cs)
    private readonly IWar? _war; private readonly QueueNow[] _queue = new QueueNow[32]; private readonly StoreNow[] _store = new StoreNow[16]; private readonly StockNow[] _stock = new StockNow[16]; private readonly LineNow[] _lines = new LineNow[256]; private readonly BuildingNow[] _all = new BuildingNow[IWar.MostBuildings + 64]; private readonly KitInfo[] _kits = new KitInfo[16]; private int _kitN;
    private IReadOnlyList<MakeInfo> _makes = []; private IReadOnlyList<RecipeInfo> _recipes = []; private IReadOnlyList<BuildingInfo> _kinds = []; private long _asked = -100; private int _linesN, _allN;
    private bool _rally, _supply, _point; private float _now; private long _treeAsked = -1; // v0.1.2 (defences W3): _point: a spotlight's Point waits for its spot
    /// <summary>Build 4: the research tree (Play/ResearchTree.cs), opened with I and the Research buttons. It replaced the Research list.</summary>
    private readonly ResearchTree _tree = new();

    public string Name => "Panels";
    public int Order => 55;
    /// <summary>The meeting point is being chosen: the next click on the ground sets it.</summary>
    public bool Rallying => _rally;

    public WarPanels(PlayContext c) => _war = c.War;
    /// <summary>Opens the Supply panel (the resource strip's click).</summary>
    public void ShowSupply(PlayContext c) { if (_supply) return; _supply = true; c.Deeds.Did("open supply"); }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; if (_war is null) return; if (_war.Tick - _asked >= 20 || _kinds.Count == 0) Ask();
        if (!input.Ctrl && !input.Alt && !c.BarOpen && c.Direct == DirectView.None && input.Take(c.Map["research"])) { _tree.Open = !_tree.Open; if (_tree.Open) c.Deeds.Did("open research"); }
        if (_tree.Open && input.Take("Escape") && !_tree.ClearFind()) _tree.Open = false; // Build 5 (item 22): Esc clears the research search first
        if (_supply && !_tree.Open && input.Take("Escape")) _supply = false; // v0.1.1b (tutorial-run note 20): Esc closes an open panel before it opens the menu
        if (_point) { if (c.ChosenBuilding < 0 || input.Take("Escape") || input.RightPressed && !input.OverPanel) { _point = false; input.RightPressed = false; return; } if (input.LeftPressed && !input.OverPanel && c.Ground(input.Mouse) is { } spot) { input.LeftPressed = input.LeftDown = input.LeftReleased = false; c.Battle.Give(new Order(OrderKind.Point, c.ChosenBuilding, spot.X, spot.Y)); c.Deeds.Did("order point"); _point = false; } return; } // v0.1.2 (defences W3)
        if (!_rally) return; if (c.ChosenBuilding < 0 || input.Take("Escape") || input.RightPressed && !input.OverPanel) { _rally = false; input.RightPressed = false; return; }
        if (input.LeftPressed && !input.OverPanel && c.Ground(input.Mouse) is { } at) { input.LeftPressed = input.LeftDown = input.LeftReleased = false; c.Battle.Give(new Order(OrderKind.Rally, c.ChosenBuilding, at.X, at.Y)); c.Deeds.Did("rally"); _rally = false; }
    }

    private void Ask()
    {
        var w = _war!; _asked = w.Tick; _makes = w.Makes; _recipes = w.Recipes; _kinds = w.BuildingKinds; _linesN = w.CopyLines(_lines); _allN = w.CopyBuildings(_all); _kitN = w.CopyKits(_kits);
    }

    private BuildingInfo? KindOf(in BuildingNow b) => b.Kind >= 0 && b.Kind < _kinds.Count ? _kinds[b.Kind] : null;

    // ---- v0.1.1 (cards, A4 note 26, the owner): what is made, fitted or chosen is a picture tile with its name and price in icons (a number red while there is less in store);
    // grey with a short red reason when it can't be had now. Resting the mouse on a tile shows its card beside the panel: the big picture, the name, the price, the time, the crew taken
    // from idle workers, what it is, and in red why not. A window with no icons (the tests' paper) gets plain buttons of the same names.
    private readonly CostCard.Stock _have = new(); private readonly Dictionary<int, string> _many = [];
    /// <summary>How many tiles go on a line of the open panel, and how wide each is.</summary>
    private static (int Across, float Wide) Tiles(IUi ui) { var room = ui is Ui u ? u.Room : Wide - 20; var across = Math.Max(1, (int)((room + 7) / (UiStyle.Tile + 7))); return (across, MathF.Max(UiStyle.Tile, (room - (across - 1) * 7) / across)); }
    /// <summary>The i-th tile of a list (ui.Call its name first). True when clicked and it can be had.</summary>
    private bool Tile(IUi ui, int i, (int Across, float Wide) t, string picture, string label, string? off, in Cost cost, float seconds, string means, int crew, bool now = false)
    {
        if (i % t.Across != 0) ui.SameLine(); if (ui is not Ui u) return ui.Tile(picture, label, t.Wide, off);
        var clicked = u.Tile(picture, label, t.Wide, off, cost, _have.Have); var spot = u.LastTile; if (now) ui.Box(spot.At + new Vector2(0, spot.Size.Y - UiStyle.Underline), new Vector2(spot.Size.X, UiStyle.Underline), Ui.Orange);
        if (u.LastHover) u.Card(picture, label, means, cost, seconds, _have.Have, crew, off); return clicked;
    }
    /// <summary>"Rifle squad (3)": a make's name with how many of it wait (v0.1.2, 3-hour run issue 15), kept once made.</summary>
    private string Waiting(string shown, int n) { var key = (shown, n); if (!_waits.TryGetValue(key, out var s)) _waits[key] = s = $"{shown} ({n})"; return s; }
    private readonly Dictionary<(string, int), string> _waits = [];
    /// <summary>"Makes 50", kept once made.</summary>
    private string Many(int n) { if (n <= 1) return ""; if (!_many.TryGetValue(n, out var s)) _many[n] = s = $"Makes {n}"; return s; }

    public void Draw(PlayContext c, IUi ui)
    {
        if (c.Direct != DirectView.None) return; // Build 5 (owner): first person hides the commander's side panels; T back to commanding brings them back
        if (_war is not { } w || c.MapOpen) return; var at = new Vector2(ui.Size.X - Wide - 8, UiStyle.PanelsY); _have.Refresh(w);
        Corner(c, ui);
        if (_tree.Open) { if (_treeAsked != _asked) { _treeAsked = _asked; _tree.Set(_makes, (s, size) => ui is Ui u ? u.Measure(s, size) : s.Length * size * 0.5f); } _tree.Draw(c, ui, w); return; } // the tree covers the rest
        if (c.ChosenBuilding >= 0 && w.Building(c.ChosenBuilding, out var b) && b.Side == Side.Humans && KindOf(b) is { } k) { Building(c, ui, at, b, k); at.X -= Wide + 8; }
        if (_supply) Supply(c, ui, at);
    }

    /// <summary>The right-hand panels end above the corner's buttons, and scroll (nothing lies over anything else).</summary>
    private static float Tall(IUi ui, Vector2 at) => MathF.Max(160, ui.Size.Y - 290 - at.Y);

    /// <summary>The buttons that open the side's panels.</summary>
    private void Corner(PlayContext c, IUi ui)
    {
        if (ui.Panel("war buttons", "", new Vector2(ui.Size.X - 156, ui.Size.Y - 280), new Vector2(148, 0), false))
        {
            ui.Call("panel.research"); if (ui.Button(_tree.Open ? "Research  (open)" : "Research", 124)) { _tree.Open = !_tree.Open; if (_tree.Open) c.Deeds.Did("open research"); }
            ui.Call("panel.supply"); if (ui.Button(_supply ? "Supply  (open)" : "Supply", 124)) { _supply = !_supply; c.Deeds.Did("open supply"); }
            ui.Call("panel.records"); if (ui.Button(Records.Open ? "Records  (open)" : "Records", 124)) Records.Open = !Records.Open; // v0.1.2 (app; B13 gap 54)
        }
        ui.EndPanel();
    }

    // ---- The building in hand

    /// <summary>A bunker of ours with men inside: "Leave" sends each squad inside to just behind its door (a move elsewhere takes them out; Stop and Hold keep them in). The bodies are read only on the click.</summary>
    private static void Bunker(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.Side != Side.Humans || b.Inside <= 0) return;
        ui.Text($"Inside: {b.Inside} of {b.Room}", Ui.Bone, 14); ui.Call("bunker.leave");
        if (!ui.Button("Leave", 120)) return;
        float x = b.X - MathF.Sin(b.Yaw) * (k.HalfDeep + 5), z = b.Z - MathF.Cos(b.Yaw) * (k.HalfDeep + 5); var sent = new HashSet<int>();
        foreach (ref readonly var m in c.Battle.Bodies) if (m.Side == Side.Humans && m.Within == b.Number && WhereIs.InBuilding(m.Where) && c.Battle.GroupOf(m.Id) is >= 0 and var g && sent.Add(g)) c.Battle.Give(new Order(OrderKind.Move, g, x, z));
        c.Deeds.Did("bunker leave");
    }

    private void Building(PlayContext c, IUi ui, Vector2 at, in BuildingNow b, BuildingInfo k)
    {
        if (!ui.Panel("building", k.Shown, at, new Vector2(Wide, Tall(ui, at)), false)) { ui.EndPanel(); return; }
        if (k.Does is Purpose.Depot or Purpose.Crate) { Holder(c, ui, b, k); ui.EndPanel(); return; } // v0.1.1 (A2, the owner): a supply depot or an ammo crate only shows what it holds
        ui.Text(k.Means, Ui.Dim, 14);
        if (b.Ruin) ui.Text("In ruins. Engineers can mend it.", Amber, 14);
        else if (b.Built < 1) ui.Text($"Being built: {b.Built * 100:0}%{(b.Why != "" ? ". " + b.Why : "")}", Amber, 14);
        else if (b.Why != "") ui.Text(b.Why, Amber, 14);
        if (b.HealthFull > 0) ui.Text($"Health {b.Health / b.HealthFull * 100:0}%{(b.CrewFull > 0 ? $"    Labourers {b.Crew} of {b.CrewFull}" : "")}", Ui.Bone, 14);
        if (!b.Ruin && b.Built >= 1)
            switch (k.Does)
            {
                case Purpose.Headquarters: Headquarters(c, ui, b); break;
                case Purpose.Works: Works(c, ui, b, k); break;
                case Purpose.Bunker: Bunker(c, ui, b, k); break;
                case Purpose.Fitting: Fitting(c, ui, b, k); break;
                case Purpose.Home: Home(ui, b); break; // v0.1.2 (economy W1)
                case Purpose.Light: Spotlight(c, ui, b); break; // v0.1.2 (defences W3)
            }
        if (k.Does is not (Purpose.Headquarters or Purpose.Home)) Store(ui, b);
        ui.Space(4); if (k.Does != Purpose.Headquarters)
        {
            ui.Call("building.remove"); if (ui.Button(b.Doomed ? "Keep it" : "Deconstruct", 140)) { c.Battle.Give(new Order(OrderKind.Deconstruct, b.Number, b.X, b.Z, b.X, b.Z, Then: b.Doomed)); c.Deeds.Did(b.Doomed ? "keep" : "deconstruct"); if (b.Built < 1) c.ChosenBuilding = -1; } // Build 5 (item 11): smart Deconstruct replaces "Take it down"
            if (b.Doomed) ui.Text("Marked for Deconstruct", Ui.Dim, 13); else if (b.Built < 1) ui.Text("Not built yet: full refund", Ui.Dim, 13);
            if (k.Does == Purpose.Gun) ui.Text("To move the gun: build a new pit, then Deconstruct this one", Ui.Dim, 13);
        }
        ui.EndPanel();
    }

    /// <summary>A fitting hall (plan K): for every squad of soldiers within its reach, a button for each kit (grey: "Needs X", or it has it); a chosen squad further off can be
    /// called in. Then the kits, their prices, and what waits. Veterancy is never here: it is earned in battle.</summary>
    private void Fitting(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        ui.Space(4); ui.Text("Fit a squad near the hall with kit", Ui.Bone, 15); var reach = MathF.Max(k.HalfWide, k.HalfDeep) + k.Reach; var here = 0;
        if (c.Sight is { } sight) foreach (ref readonly var g in sight.Groups)
        {
            if (g.Side != Side.Humans || g.Kind != GroupKind.Squad || g.Able == 0 || !g.Player) continue; var far = Vector2.Distance(new Vector2(g.X, g.Z), new Vector2(b.X, b.Z));
            if (far > reach)
            {
                if (!c.Chosen.Contains(g.Number)) continue; ui.Text($"Squad {g.Number + 1} is {far:0} m away.", Amber, 13); ui.SameLine(); ui.Call("fitting.come");
                if (ui.Button("Come here", 120)) { c.Battle.Give(new Order(OrderKind.Move, g.Number, b.X + MathF.Sin(b.Yaw) * (k.HalfDeep + 6), b.Z + MathF.Cos(b.Yaw) * (k.HalfDeep + 6))); c.Deeds.Did("fitting come"); } continue;
            }
            here++; var has = ""; for (var i = 0; i < _kitN; i++) if ((g.Kits & 1u << _kits[i].Number) != 0) has += (has == "" ? "" : ", ") + _kits[i].Shown.ToLowerInvariant();
            ui.Text($"Squad {g.Number + 1}{(g.Squads > 1 ? $" ({g.Squads} squads joined)" : "")}: {(has == "" ? "no kit yet" : has)}", Ui.Bone, 14); var tiles = Tiles(ui);
            for (var i = 0; i < _kitN; i++)
            {
                var kit = _kits[i]; var off = kit.Locked != "" ? "Needs " + (kit.Locked.StartsWith("Research: ") ? kit.Locked[10..] : kit.Locked) : (g.Kits & 1u << kit.Number) != 0 ? "Has it" : null;
                ui.Call($"kit.{kit.Name}.{g.Number}"); if (Tile(ui, i, tiles, CostCard.KitPicture(kit.Name), kit.Shown, off, kit.Cost, kit.Seconds, kit.Means, 0)) { c.Battle.Give(new Order(OrderKind.Make, b.Number, g.Number + 1, What: kit.Number)); c.Deeds.Did("kit " + kit.Name); }
            }
        }
        if (here == 0) ui.Text("No squad near", Ui.Dim, 13);
        var n = _war!.CopyQueue(b.Number, _queue); for (var i = 0; i < n; i++)
        {
            var q = _queue[i]; var name = q.Make >= 0 && q.Make < _kitN ? _kits[q.Make].Shown : "Kit"; ui.Call($"queue.kit.{i}");
            if (ui.Button($"{name}{(q.Part > 0 ? $"  {q.Part * 100:0}%" : q.Paid ? "  paid" : "")}{(q.Why != "" ? "  (" + q.Why + ")" : "")}   x", Wide - 28)) { c.Battle.Give(new Order(OrderKind.Unmake, b.Number, What: i)); c.Deeds.Did("unmake"); }
        }
    }

    /// <summary>v0.1.2 (economy W1): a home: its beds, and the population over the whole side (the cap the homes give).</summary>
    /// <summary>v0.1.2 (defences W3): a spotlight: Point (the next click on the ground: it turns there and holds) and Sweep (back to sweeping its arc).</summary>
    private void Spotlight(PlayContext c, IUi ui, in BuildingNow b)
    {
        ui.Call("order.point"); if (ui is Ui u ? u.IconButton("order.point", _point ? "[Point]" : "Point", 140, null, _point) : ui.Button(_point ? "[Point]" : "Point", 140)) { _point = !_point; _rally = false; if (_point) c.Deeds.Did("point"); }
        ui.SameLine(); ui.Call("order.sweep"); if (ui is Ui u2 ? u2.IconButton("order.sweep", "Sweep", 140, null, false) : ui.Button("Sweep", 140)) { _point = false; c.Battle.Give(new Order(OrderKind.Sweep, b.Number)); c.Deeds.Did("order sweep"); }
        if (_point) ui.Text("Click where it points", Ui.Dim, 13);
    }

    private void Home(IUi ui, in BuildingNow b)
    {
        var w = _war!.War; ui.Text($"Beds {b.Beds}", Ui.Bone, 14); ui.Text($"Population {w.Population} / {w.PopulationCap}", w.Population >= w.PopulationCap ? Amber : Ui.Dim, 14);
    }

    /// <summary>The ship: two lines, one for research and one for people, vehicles and officers. Several wait in each; the first goes on. v0.1.2: its bunks count toward the cap;
    /// each make's tile says how many of it wait (3-hour run issue 15).</summary>
    private void Headquarters(PlayContext c, IUi ui, in BuildingNow b)
    {
        var w = _war!.War; ui.Text($"Bunks {b.Beds}    Population {w.Population} / {w.PopulationCap}", w.Population >= w.PopulationCap ? Amber : Ui.Bone, 14);
        ui.Space(4); ui.Text("Make", Ui.Bone, 15); var queued = _war.CopyQueue(b.Number, _queue);
        var n = 0; var tiles = Tiles(ui); foreach (var m in _makes)
        {
            if (m.Side != Side.Humans || m.Made == Made.Research) continue; ui.Call("make." + m.Name); var waits = 0; for (var i = 0; i < queued; i++) if (_queue[i].Make == m.Number) waits++;
            if (Tile(ui, n++, tiles, CostCard.MakePicture(m.Name), waits > 0 ? Waiting(m.Shown, waits) : m.Shown, m.Why != "" ? m.Why : null, m.Cost, m.Seconds, m.Means, m.Crew)) { c.Battle.Give(new Order(OrderKind.Make, b.Number, What: m.Number)); c.Deeds.Did("make " + m.Name); }
        }
        Queue(c, ui, b, false); /* v0.1.1b (tutorial-run note 17): the waiting ones only, as buttons with their x; no heading, no "Nothing queued" */ ui.Space(4); ui.Text("Research", Ui.Bone, 15); Queue(c, ui, b, true); ui.Call("ship.research"); if (ui.Button(_tree.Open ? "Research tree (open)" : "Research tree  (I)", 180)) { _tree.Open = !_tree.Open; if (_tree.Open) c.Deeds.Did("open research"); } /* the tree itself is in the research tree, so this one stays short */
        ui.Space(4); ui.Call("rally"); if (ui.Button(_rally ? "Click on the ground" : "Meeting point", 180)) _rally = !_rally; // v0.1.1b (note 17): the button alone
    }


    /// <summary>What waits in one of the two lines. A click takes one back and pays it back.</summary>
    private void Queue(PlayContext c, IUi ui, in BuildingNow b, bool research)
    {
        var n = _war!.CopyQueue(b.Number, _queue); var shown = 0; for (var i = 0; i < n; i++)
        {
            var q = _queue[i]; if (q.Make < 0 || q.Make >= _makes.Count || (_makes[q.Make].Made == Made.Research) != research) continue; var m = _makes[q.Make];
            var words = $"{m.Shown}{(q.Part > 0 ? $"  {q.Part * 100:0}%" : q.Paid ? "  paid" : "")}{(q.Why != "" ? "  (" + q.Why + ")" : "")}"; ui.Call($"queue.{(research ? "research" : "make")}.{shown}");
            if (ui.Button(words + "   x", Wide - 28)) { c.Battle.Give(research ? new Order(OrderKind.Research, -1, -1, What: q.Make) : new Order(OrderKind.Unmake, b.Number, What: i)); c.Deeds.Did(research ? "research remove" : "unmake"); } shown++;
        }
    }

    /// <summary>A works: what it makes, chosen from its own recipes. The gun works has the guns and the armed truck.</summary>
    private void Works(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        ui.Space(4); ui.Text(b.Recipe >= 0 && b.Recipe < _recipes.Count ? $"Makes {_recipes[b.Recipe].Shown.ToLowerInvariant()}{(b.Busy > 0 ? $": {b.Busy * 100:0}%" : "")}" : "Choose what to make:", b.Recipe >= 0 ? Green : Amber, 15);
        var n = 0; var tiles = Tiles(ui); foreach (var r in _recipes)
        {
            if (r.Building != k.Name) continue; ui.Call("recipe." + WarBar.Key(r.Shown)); // the one making now is underlined
            if (Tile(ui, n++, tiles, CostCard.RecipePicture(r.Name, r.Makes), r.Shown, r.Locked != "" ? "Needs " + r.Locked : null, r.From, r.Seconds, Many(r.Many), r.Crew, r.Number == b.Recipe)) { c.Battle.Give(new Order(OrderKind.Switch, b.Number, What: r.Number)); c.Deeds.Did("recipe " + WarBar.Key(r.Shown)); }
        }
        if (b.Recipe >= 0) { ui.Call("recipe.none"); if (ui.Button("Stop production", 140)) c.Battle.Give(new Order(OrderKind.Switch, b.Number, What: -1)); }
    }

    private void Store(IUi ui, in BuildingNow b)
    {
        var n = _war!.CopyStore(b.Number, _store); if (n == 0) return; var s = ""; for (var i = 0; i < n; i++) { ref var g = ref _store[i]; if (g.Has == 0 && g.Coming == 0) continue; s += $"{(s == "" ? "" : "   ")}{_war.NameOf(g.Good)} {g.Has}{(g.Coming > 0 ? $" (+{g.Coming})" : "")}"; }
        ui.Text(s == "" ? "Holds nothing." : "Holds: " + s, Ui.Bone, 14);
    }

    /// <summary>v0.1.1 (A2, the owner): a supply depot or an ammo crate: its name (the panel's title), health, what it holds and the most it holds ("Laser cartridges 120 / 200"),
    /// nothing else. Ammunition it has none of is red. v0.1.2 (crates W2, B2): an ammo crate isn't built, so it has no Deconstruct; it shows its three kinds with a switch for each
    /// (lit: that kind is put in it; off: never, what is in it stays and can still be taken).</summary>
    private void Holder(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        if (b.Ruin) ui.Text("In ruins", Amber, 14); else if (b.Built < 1) ui.Text($"Being built: {b.Built * 100:0}%", Amber, 14);
        if (b.HealthFull > 0) ui.Text($"Health {b.Health / b.HealthFull * 100:0}%", Ui.Bone, 14);
        if (b.Ruin || b.Built < 1) return; var n = _war!.CopyStore(b.Number, _store);
        if (k.Does == Purpose.Crate) { Crate(c, ui, b, n); return; }
        for (var i = 0; i < n; i++) { ref var g = ref _store[i]; var ammo = g.Good is Good.Cartridges or Good.Shells or Good.Rockets; if (!ammo && g.Has == 0 || g.Most <= 0 && g.Has == 0) continue; var ink = ammo && g.Has == 0 ? Red : Ui.Bone; if (ui is Ui u) u.Holding(g.Good, g.Has, Math.Max(g.Most, g.Has), ink, name: _war.NameOf(g.Good)); else ui.Text($"{_war.NameOf(g.Good)} {g.Has} / {Math.Max(g.Most, g.Has)}", ink, 14); }
    }

    private static readonly Good[] CrateGoods = [Good.Cartridges, Good.Shells, Good.Rockets];
    private static readonly string[] CrateSwitches = ["crate.takes.ammo", "crate.takes.shells", "crate.takes.rockets"], CrateWords = ["Cartridges", "Shells", "Rockets"];
    /// <summary>v0.1.2 (crates W2): an ammo crate's three kinds, each "has / most" (most: what a crate holds of it, war.json supply), and the three switches in a row.</summary>
    private void Crate(PlayContext c, IUi ui, in BuildingNow b, int n)
    {
        var su = c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d } ? d.Supply : null;
        for (var j = 0; j < CrateGoods.Length; j++)
        {
            var good = CrateGoods[j]; var has = 0; for (var i = 0; i < n; i++) if (_store[i].Good == good) has = _store[i].Has;
            var most = Math.Max(has, good switch { Good.Cartridges => su?.CrateCartridges ?? 0, Good.Shells => su?.CrateShells ?? 0, _ => su?.CrateRockets ?? 0 }); var on = (b.Takes & 1 << j) != 0; var ink = !on ? Ui.Dim : has == 0 ? Red : Ui.Bone;
            if (ui is Ui u) u.Holding(good, has, most, ink, name: _war!.NameOf(good)); else ui.Text($"{_war!.NameOf(good)} {has} / {most}", ink, 14);
        }
        ui.Space(4); var wide = MathF.Floor((Wide - 2 * UiStyle.Pad - 2 * 7) / 3);
        for (var j = 0; j < CrateSwitches.Length; j++)
        {
            if (j > 0) ui.SameLine(); var name = CrateSwitches[j]; var on = (b.Takes & 1 << j) != 0; ui.Call(name);
            if (ui is Ui u ? u.IconButton(name, CrateWords[j], wide, null, on) : ui.Button(on ? "[" + CrateWords[j] + "]" : CrateWords[j], wide)) { c.Battle.Give(new Order(OrderKind.Takes, b.Number, What: b.Takes ^ 1 << j)); c.Deeds.Did("crate takes"); }
        }
    }

    /// <summary>v0.1.1b (tutorial-run note 30): one line of supply that needs the player: held up (no labourer free) or cut. "Ore Mine to supply depot: waiting for carriers".</summary>
    private void Line(IUi ui, in LineNow l)
    {
        var from = _war!.Building(l.From, out var f) && KindOf(f) is { } k ? k.Shown : "?"; var to = _war.Building(l.To, out var t) && KindOf(t) is { } k2 ? k2.Shown : "?";
        ui.Text($"{from} to {to.ToLowerInvariant()}: {(l.Why == "" ? "" : char.ToLowerInvariant(l.Why[0]) + l.Why[1..])}", l.State == LineState.Cut ? Red : Amber, 14);
    }
    private static bool Stuck(in LineNow l) => l.State == LineState.Cut || l.State == LineState.Waiting && l.Why is not ("" or "Nothing there to bring");

    // ---- The side's panels

    /// <summary>The Supply panel, short (v0.1.1b, note 30): labourers, goods running low, and only the lines that are held up or cut.</summary>
    private void Supply(PlayContext c, IUi ui, Vector2 at)
    {
        if (ui.Panel("supply", "Supply", at, new Vector2(Wide, Tall(ui, at)), false))
        {
            var w = _war!.War; ui.Text($"Labourers {w.Labourers}: {Math.Max(0, w.Labourers - w.Carrying - w.LabourersIdle)} at work, {w.Carrying} carrying, {w.LabourersIdle} idle", Ui.Bone, 14); // v0.1.2 (3-hour run issue 1)
            ui.Text($"Population {w.Population} / {w.PopulationCap}", w.Population >= w.PopulationCap ? Amber : Ui.Dim, 14);
            var low = ""; var n = _war.CopyStocks(Side.Humans, _stock); for (var i = 0; i < n; i++) { ref var s = ref _stock[i]; if (s.Out > s.In && s.Ready < (s.Out - s.In) * 5) low += (low == "" ? "" : ", ") + _war.NameOf(s.Good).ToLowerInvariant(); }
            if (low != "") ui.Text("Running low: " + low, Amber, 14);
            for (var i = 0; i < _linesN; i++) if (Stuck(_lines[i])) Line(ui, _lines[i]);
            // v0.1.2 (3-hour run issue 9): buildings held up for hands, each kind of want kept apart: no crew, waiting for carriers, waiting for diggers.
            var shown = 0; for (var i = 0; i < _allN && shown < 10; i++)
            {
                ref var b = ref _all[i]; if (b.Side != Side.Humans || b.Ruin || KindOf(b) is not { } k || !(b.Why.StartsWith("No crew", StringComparison.Ordinal) || b.Why is "Waiting for carriers" or "Waiting for diggers" or "Waiting for a supply depot")) continue;
                ui.Text($"{k.Shown}: {b.Why}", Amber, 14); shown++;
            }
        }
        ui.EndPanel();
    }

    public void Dispose() { }
}
