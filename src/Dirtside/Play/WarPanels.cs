using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The war's panels: the building in hand (the headquarters with its two lines, a works and what it makes, a depot and its supply), and beside them research, supply over the
/// whole side and the alerts. Everything shown is asked of <see cref="IWar"/>; every button gives an <see cref="Order"/>. What can't be done now is grey and says why, with the count where a limit bites.
/// </summary>
public sealed class WarPanels : IPlayPart
{
    private const float Wide = 400; private static readonly Vector4 Green = new(0.42f, 0.66f, 0.26f, 1), Amber = new(0.95f, 0.52f, 0.07f, 1), Red = new(0.95f, 0.12f, 0.06f, 1);
    private readonly IWar? _war; private readonly QueueNow[] _queue = new QueueNow[32]; private readonly StoreNow[] _store = new StoreNow[16]; private readonly StockNow[] _stock = new StockNow[16]; private readonly LineNow[] _lines = new LineNow[256]; private readonly BuildingNow[] _all = new BuildingNow[1300]; private readonly News[] _news = new News[64]; private readonly KitInfo[] _kits = new KitInfo[16]; private int _kitN;
    private IReadOnlyList<MakeInfo> _makes = []; private IReadOnlyList<RecipeInfo> _recipes = []; private IReadOnlyList<BuildingInfo> _kinds = []; private long _asked = -100; private int _linesN, _allN, _newsN;
    private bool _rally, _supply, _research, _alerts = true; private float _now;

    public string Name => "Panels";
    public int Order => 55;
    public IReadOnlyList<(string Key, string What)> Keys => _war is null ? [] : [("Click a building", "its panel: what it makes, what it holds, what is wrong"), ("Home", "the last alert")];
    /// <summary>The meeting point is being chosen: the next click on the ground sets it.</summary>
    public bool Rallying => _rally;

    public WarPanels(PlayContext c) => _war = c.War;
    /// <summary>Opens the Supply panel (the resource strip's click).</summary>
    public void ShowSupply(PlayContext c) { if (_supply) return; _supply = true; c.Deeds.Did("open supply"); }

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; if (_war is null) return; if (_war.Tick - _asked >= 20 || _kinds.Count == 0) Ask();
        if (!_rally) return; if (c.ChosenBuilding < 0 || input.Take("Escape") || input.RightPressed && !input.OverPanel) { _rally = false; input.RightPressed = false; return; }
        if (input.LeftPressed && !input.OverPanel && c.Ground(input.Mouse) is { } at) { input.LeftPressed = input.LeftDown = input.LeftReleased = false; c.Battle.Give(new Order(OrderKind.Rally, c.ChosenBuilding, at.X, at.Y)); c.Deeds.Did("rally"); _rally = false; }
    }

    private void Ask()
    {
        var w = _war!; _asked = w.Tick; _makes = w.Makes; _recipes = w.Recipes; _kinds = w.BuildingKinds; _linesN = w.CopyLines(_lines); _allN = w.CopyBuildings(_all); _newsN = w.CopyNews(_news); _kitN = w.CopyKits(_kits);
    }

    private BuildingInfo? KindOf(in BuildingNow b) => b.Kind >= 0 && b.Kind < _kinds.Count ? _kinds[b.Kind] : null;
    private string Price(Cost cost)
    {
        var s = ""; foreach (var g in (ReadOnlySpan<Good>)[Good.Iron, Good.Copper, Good.Coal, Good.Food, Good.Howitzer, Good.Mortar]) if (cost[g] > 0) s += $"{(s == "" ? "" : ", ")}{cost[g]} {_war!.NameOf(g).ToLowerInvariant()}"; return s == "" ? "free" : s;
    }

    public void Draw(PlayContext c, IUi ui)
    {
        if (_war is not { } w || c.MapOpen) return; var at = new Vector2(ui.Size.X - Wide - 8, UiStyle.PanelsY);
        Corner(c, ui);
        if (c.ChosenBuilding >= 0 && w.Building(c.ChosenBuilding, out var b) && b.Side == Side.Humans && KindOf(b) is { } k) { Building(c, ui, at, b, k); at.X -= Wide + 8; }
        if (_research) { Research(c, ui, at); at.X -= Wide + 8; }
        if (_supply) Supply(c, ui, at);
        if (_alerts) Alerts(c, ui);
    }

    /// <summary>The right-hand panels end above the corner's buttons and the alerts, and scroll (nothing lies over anything else).</summary>
    private static float Tall(IUi ui, Vector2 at) => MathF.Max(160, ui.Size.Y - 290 - at.Y);

    /// <summary>Three buttons that open the side's panels.</summary>
    private void Corner(PlayContext c, IUi ui)
    {
        if (ui.Panel("war buttons", "", new Vector2(ui.Size.X - 156, ui.Size.Y - 280), new Vector2(148, 0), false))
        {
            ui.Call("panel.research"); if (ui.Button(_research ? "Research  (open)" : "Research", 124)) { _research = !_research; c.Deeds.Did("open research"); }
            ui.Call("panel.supply"); if (ui.Button(_supply ? "Supply  (open)" : "Supply", 124)) { _supply = !_supply; c.Deeds.Did("open supply"); }
            ui.Call("panel.alerts"); if (ui.Button(_alerts ? "Alerts  (open)" : "Alerts", 124)) _alerts = !_alerts;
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
        foreach (ref readonly var m in c.Battle.Bodies) if (m.Side == Side.Humans && m.Within == b.Number && m.Where == 3 && c.Battle.GroupOf(m.Id) is >= 0 and var g && sent.Add(g)) c.Battle.Give(new Order(OrderKind.Move, g, x, z));
        c.Deeds.Did("bunker leave");
    }

    private void Building(PlayContext c, IUi ui, Vector2 at, in BuildingNow b, BuildingInfo k)
    {
        if (!ui.Panel("building", k.Shown, at, new Vector2(Wide, Tall(ui, at)), false)) { ui.EndPanel(); return; }
        ui.Text(k.Means, Ui.Dim, 14);
        if (b.Ruin) ui.Text("In ruins. Engineers can mend it.", Amber, 14);
        else if (b.Built < 1) ui.Text($"Being built: {b.Built * 100:0}%{(b.Why != "" ? ". " + b.Why : "")}", Amber, 14);
        else if (b.Why != "") ui.Text(b.Why, Amber, 14);
        if (b.HealthFull > 0) ui.Text($"Health {b.Health / b.HealthFull * 100:0}%{(b.CrewFull > 0 ? $"    Workers {b.Crew} of {b.CrewFull}" : "")}", Ui.Bone, 14);
        if (!b.Ruin && b.Built >= 1)
            switch (k.Does)
            {
                case Purpose.Headquarters: Headquarters(c, ui, b); break;
                case Purpose.Works: Works(c, ui, b, k); break;
                case Purpose.Depot: Depot(c, ui, b); break;
                case Purpose.Bunker: Bunker(c, ui, b, k); break;
                case Purpose.Fitting: Fitting(c, ui, b, k); break;
            }
        if (k.Does != Purpose.Headquarters && k.Does != Purpose.Depot) Store(ui, b);
        ui.Space(4); if (k.Does != Purpose.Headquarters)
        {
            ui.Call("depot.first"); if (ui.Button(b.First ? "First: yes" : "First", 120)) { c.Battle.Give(new Order(OrderKind.First, b.Number, What: b.First ? 0 : 1)); c.Deeds.Did("first"); }
            ui.SameLine(); ui.Call("building.remove"); if (ui.Button(b.Built < 1 ? "Give it up" : "Take it down", 140)) { c.Battle.Give(new Order(OrderKind.Remove, b.Number)); c.ChosenBuilding = -1; }
            ui.Text("First: Engineers and trucks see to it before all others.", Ui.Dim, 13);
            if (k.Does == Purpose.Gun) ui.Text("To move this gun: build a new pit where you want it, then take this one down. The gun goes to the nearest store, and trucks bring it to the new pit.", Ui.Dim, 13);
        }
        ui.EndPanel();
    }

    /// <summary>A fitting hall (plan K): for every squad of soldiers within its reach, a button for each kit (grey: "First research: X", or it has it); a chosen squad further off can be
    /// called in. Then the kits, their prices, and what waits. Veterancy is never here: it is earned in battle.</summary>
    private void Fitting(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        ui.Space(4); ui.Text("Fit a squad with kit. It must stand within reach of the hall.", Ui.Bone, 15); var reach = MathF.Max(k.HalfWide, k.HalfDeep) + k.Reach; var here = 0;
        if (c.Sight is { } sight) foreach (ref readonly var g in sight.Groups)
        {
            if (g.Side != Side.Humans || g.Kind != GroupKind.Squad || g.Able == 0 || !g.Player) continue; var far = Vector2.Distance(new Vector2(g.X, g.Z), new Vector2(b.X, b.Z));
            if (far > reach)
            {
                if (!c.Chosen.Contains(g.Number)) continue; ui.Text($"Squad {g.Number + 1} is {far:0} m away.", Amber, 13); ui.SameLine(); ui.Call("fitting.come");
                if (ui.Button("Come here", 120)) { c.Battle.Give(new Order(OrderKind.Move, g.Number, b.X + MathF.Sin(b.Yaw) * (k.HalfDeep + 6), b.Z + MathF.Cos(b.Yaw) * (k.HalfDeep + 6))); c.Deeds.Did("fitting come"); } continue;
            }
            here++; var has = ""; for (var i = 0; i < _kitN; i++) if ((g.Kits & 1u << _kits[i].Number) != 0) has += (has == "" ? "" : ", ") + _kits[i].Shown.ToLowerInvariant();
            ui.Text($"Squad {g.Number + 1}{(g.Squads > 1 ? $" ({g.Squads} squads joined)" : "")}: {(has == "" ? "no kit yet" : has)}", Ui.Bone, 14);
            for (var i = 0; i < _kitN; i++)
            {
                var kit = _kits[i]; var off = kit.Locked != "" ? "First research: " + (kit.Locked.StartsWith("Research: ") ? kit.Locked[10..] : kit.Locked) : (g.Kits & 1u << kit.Number) != 0 ? "Has it" : null;
                if (i % 2 == 1) ui.SameLine(); ui.Call($"kit.{kit.Name}.{g.Number}"); if (ui.Button(kit.Shown, 180, off)) { c.Battle.Give(new Order(OrderKind.Make, b.Number, g.Number + 1, What: kit.Number)); c.Deeds.Did("kit " + kit.Name); }
            }
        }
        if (here == 0) ui.Text("No squad stands here. Choose one and bring it near the hall.", Ui.Dim, 13);
        ui.Text("A squad takes only so many kits (F1: Kit slots), each once. The men keep it: a new man takes a dead man's kit. Veterans can't be made here: they are made in battle.", Ui.Dim, 13);
        for (var i = 0; i < _kitN; i++) ui.Text($"{_kits[i].Shown}: {_kits[i].Means} {Price(_kits[i].Cost)}, {_kits[i].Seconds:0} s.", _kits[i].Locked != "" ? Ui.Dim : Ui.Bone, 13);
        ui.Text("Waiting now (click one to take it back and get its price back):", Ui.Dim, 13);
        var n = _war!.CopyQueue(b.Number, _queue); for (var i = 0; i < n; i++)
        {
            var q = _queue[i]; var name = q.Make >= 0 && q.Make < _kitN ? _kits[q.Make].Shown : "Kit"; ui.Call($"queue.kit.{i}");
            if (ui.Button($"{name}{(q.Part > 0 ? $"  {q.Part * 100:0}%" : q.Paid ? "  paid" : "")}{(q.Why != "" ? "  (" + q.Why + ")" : "")}   x", Wide - 28)) { c.Battle.Give(new Order(OrderKind.Unmake, b.Number, What: i)); c.Deeds.Did("unmake"); }
        }
        if (n == 0) ui.Text("Nothing waits.", Ui.Dim, 13);
    }

    /// <summary>The ship: two lines, one for research and one for people, trucks and officers. Several wait in each; the first goes on.</summary>
    private void Headquarters(PlayContext c, IUi ui, in BuildingNow b)
    {
        ui.Space(4); ui.Text("Make (several can wait)", Ui.Bone, 15);
        var n = 0; foreach (var m in _makes)
        {
            if (m.Side != Side.Humans || m.Made == Made.Research) continue; if (n++ % 2 == 1) ui.SameLine(); ui.Call("make." + m.Name);
            if (ui.Button(Shown(c, m), 180, m.Why != "" ? m.Why : null)) { c.Battle.Give(new Order(OrderKind.Make, b.Number, FillFor(c, m), What: m.Number)); c.Deeds.Did("make " + m.Name); }
        }
        foreach (var m in _makes) if (m.Side == Side.Humans && m.Made != Made.Research) ui.Text($"{m.Shown}: {Price(m.Cost)}, {m.Seconds:0} s. {m.Means}", Ui.Dim, 13);
        ui.Text("Waiting now (click one to take it back and get its price back):", Ui.Dim, 13);
        Queue(c, ui, b, false); ui.Space(4); ui.Text("Research (one at a time)", Ui.Bone, 15); Queue(c, ui, b, true); ui.Call("ship.research"); if (ui.Button(_research ? "Research panel (open)" : "Research panel", 180)) { _research = !_research; c.Deeds.Did("open research"); } /* the list itself is in the Research panel, so this one stays short */
        ui.Space(4); ui.Call("rally"); if (ui.Button(_rally ? "Click on the ground..." : "Meeting point", 180)) _rally = !_rally; ui.SameLine(); ui.Text(b.RallyX != 0 || b.RallyZ != 0 ? "New people go there." : "New people wait at the ship.", Ui.Dim, 13);
    }

    /// <summary>Fill a squad goes to the chosen squad (its group number + 1), else to the thinnest (0).</summary>
    internal static float FillFor(PlayContext c, in MakeInfo m)
    {
        if (m.Made != Made.Refill || c.Sight is not { } s) return 0; foreach (ref readonly var g in s.Groups) if (g.Side == Side.Humans && g.Kind == GroupKind.Squad && c.Chosen.Contains(g.Number)) return g.Number + 1; return 0;
    }
    /// <summary>"Fill squad 5" while squad 5 is chosen.</summary>
    internal static string Shown(PlayContext c, in MakeInfo m) { var f = FillFor(c, m); return f >= 1 ? $"Fill squad {f:0}" : m.Shown; }

    /// <summary>What waits in one of the two lines. A click takes one back and pays it back.</summary>
    private void Queue(PlayContext c, IUi ui, in BuildingNow b, bool research)
    {
        var n = _war!.CopyQueue(b.Number, _queue); var shown = 0; for (var i = 0; i < n; i++)
        {
            var q = _queue[i]; if (q.Make < 0 || q.Make >= _makes.Count || (_makes[q.Make].Made == Made.Research) != research) continue; var m = _makes[q.Make];
            var words = $"{m.Shown}{(q.Part > 0 ? $"  {q.Part * 100:0}%" : q.Paid ? "  paid" : "")}{(q.Why != "" ? "  (" + q.Why + ")" : "")}"; ui.Call($"queue.{(research ? "research" : "make")}.{shown}");
            if (ui.Button(words + "   x", Wide - 28)) { c.Battle.Give(new Order(OrderKind.Unmake, b.Number, What: i)); c.Deeds.Did("unmake"); } shown++;
        }
        if (shown == 0) ui.Text(research ? "Nothing is being researched." : "Nothing waits.", Ui.Dim, 13);
    }

    private void ResearchButtons(PlayContext c, IUi ui, int ship)
    {
        var n = 0; foreach (var m in _makes)
        {
            if (m.Side != Side.Humans || m.Made != Made.Research) continue; n++; ui.Call("research." + m.Name); // one a row, so that the whole name can be read
            var off = m.Done ? "Done" : m.Why != "" ? m.Why : null; if (ui.Button(m.Done ? m.Shown + ": done" : m.Shown, Wide - 28, off)) { c.Battle.Give(new Order(OrderKind.Make, ship, What: m.Number)); c.Deeds.Did("research " + m.Name); }
        }
        if (n == 0) ui.Text("Nothing to research.", Ui.Dim, 13);
    }

    /// <summary>A works: what it makes, chosen from its own recipes. The gun works has the guns and the armed truck.</summary>
    private void Works(PlayContext c, IUi ui, in BuildingNow b, BuildingInfo k)
    {
        ui.Space(4); ui.Text(b.Recipe >= 0 && b.Recipe < _recipes.Count ? $"Makes {_recipes[b.Recipe].Shown.ToLowerInvariant()}{(b.Busy > 0 ? $": {b.Busy * 100:0}%" : "")}" : "Stands still. Choose what it makes:", b.Recipe >= 0 ? Green : Amber, 15);
        var n = 0; foreach (var r in _recipes)
        {
            if (r.Building != k.Name) continue; if (n++ % 2 == 1) ui.SameLine(); ui.Call("recipe." + WarBar.Key(r.Shown));
            if (ui.Button(r.Number == b.Recipe ? r.Shown + "  (now)" : r.Shown, 180, r.Locked != "" ? r.Locked : null)) { c.Battle.Give(new Order(OrderKind.Switch, b.Number, What: r.Number)); c.Deeds.Did("recipe " + WarBar.Key(r.Shown)); }
        }
        foreach (var r in _recipes) if (r.Building == k.Name) ui.Text($"{r.Shown}: {r.Many} from {Price(r.From)}, {r.Seconds:0} s", Ui.Dim, 13);
        if (b.Recipe >= 0) { ui.Call("recipe.none"); if (ui.Button("Stand still", 120)) c.Battle.Give(new Order(OrderKind.Switch, b.Number, What: -1)); }
    }

    private void Store(IUi ui, in BuildingNow b)
    {
        var n = _war!.CopyStore(b.Number, _store); if (n == 0) return; var s = ""; for (var i = 0; i < n; i++) { ref var g = ref _store[i]; if (g.Has == 0 && g.Coming == 0) continue; s += $"{(s == "" ? "" : "   ")}{_war.NameOf(g.Good)} {g.Has}{(g.Coming > 0 ? $" (+{g.Coming})" : "")}"; }
        ui.Text(s == "" ? "Holds nothing." : "Holds: " + s, Ui.Bone, 14);
    }

    /// <summary>A depot: what lies in it, how much it is kept filled, and the line that brings it.</summary>
    private void Depot(PlayContext c, IUi ui, in BuildingNow b)
    {
        var n = _war!.CopyStore(b.Number, _store); var want = -1f; ui.Space(4);
        for (var i = 0; i < n; i++) { ref var g = ref _store[i]; if (g.Most <= 0 && g.Has == 0) continue; ui.Text($"{_war.NameOf(g.Good)}: {g.Has} of {g.Most}{(g.Coming > 0 ? $", {g.Coming} coming" : "")}{(g.Want > 0 ? $", kept at {g.Want}" : "")}", g.Has == 0 && g.Want > 0 ? Amber : Ui.Bone, 14); if (g.Good == Good.Rounds && g.Most > 0) want = MathF.Round(g.Want * 100f / g.Most); } // Most: the room for this one kind
        var minutes = Minutes(b.Number); ui.Text(minutes < 0 ? "Nobody has drawn from it yet." : $"About {minutes:0} minutes of fighting left here, as they shoot now.", minutes is >= 0 and < 5 ? Red : Green, 14);
        if (want >= 0) { var v = want; ui.Call("depot.want"); if (ui.Slider("depot want", "Keep it filled to (%)", ref v, 0, 100, "0")) c.Battle.Give(new Order(OrderKind.Want, b.Number, What: (int)MathF.Round(v))); }
        for (var i = 0; i < _linesN; i++) if (_lines[i].To == b.Number) Line(ui, _lines[i]);
    }

    private void Line(IUi ui, in LineNow l)
    {
        var ship = _war!.Building(l.From, out var f) && KindOf(f) is { Does: Purpose.Headquarters }; var from = KindOf(f) is { } k && l.From == f.Number ? k.Shown : "a store"; var to = _war.Building(l.To, out var t) && KindOf(t) is { } k2 ? k2.Shown : "a store";
        var empty = l.State == LineState.Quiet || l.Why == "Nothing there to bring"; var state = l.State switch { LineState.Moving => "on its way", LineState.Waiting when !empty => "waits", LineState.Cut => "CUT", _ => "nothing to bring" };
        var why = empty ? ship ? " (the ship keeps back what building needs: F1, The ship keeps for building)" : "" : l.Why != "" ? ". " + l.Why : "";
        ui.Text($"{from} to {to.ToLowerInvariant()}: {state}, {l.Trucks} truck{(l.Trucks == 1 ? "" : "s")}{why}", l.State == LineState.Cut ? Red : l.State == LineState.Waiting && !empty ? Amber : Ui.Bone, 14);
    }

    /// <summary>Minutes of fighting in a store at the side's use of the last two minutes; -1: nothing is used.</summary>
    private float Minutes(int building)
    {
        var n = _war!.CopyStocks(Side.Humans, _stock); float out1 = 0; for (var i = 0; i < n; i++) if (_stock[i].Good == Good.Rounds) out1 = _stock[i].Out; if (out1 <= 0.01f) return -1;
        var m = _war.CopyStore(building, _store); for (var i = 0; i < m; i++) if (_store[i].Good == Good.Rounds) return _store[i].Has / out1; return 0;
    }

    // ---- The side's panels

    private void Research(PlayContext c, IUi ui, Vector2 at)
    {
        if (ui.Panel("research", "Research", at, new Vector2(Wide, Tall(ui, at)), false))
        {
            ui.Text("The ship researches one thing at a time. Most open something new.", Ui.Dim, 14); var ship = _war!.War.Ours; ResearchButtons(c, ui, ship);
            foreach (var m in _makes) if (m.Side == Side.Humans && m.Made == Made.Research) ui.Text($"{m.Shown}: {m.Means} {Price(m.Cost)}, {m.Seconds / 60:0.#} min.", m.Done ? Ui.Dim : Ui.Bone, 13);
            if (_war.Building(ship, out var b)) Queue(c, ui, b, true);
        }
        ui.EndPanel();
    }

    private void Supply(PlayContext c, IUi ui, Vector2 at)
    {
        if (ui.Panel("supply", "Supply", at, new Vector2(Wide, Tall(ui, at)), false))
        {
            var w = _war!.War; ui.Text($"Trucks {w.Trucks}, {w.TrucksIdle} with nothing to do.    Workers {w.Workers}, {w.WorkersFree} free.", Ui.Bone, 14);
            ui.Call("make.truck"); var truck = -1; for (var i = 0; i < _makes.Count; i++) if (_makes[i].Made == Made.Truck) truck = i;
            if (truck >= 0 && ui.Button("One more truck", 180, _makes[truck].Why != "" ? _makes[truck].Why : null)) { c.Battle.Give(new Order(OrderKind.Make, w.Ours, What: truck)); c.Deeds.Did("make truck"); }
            var first = ""; float front = 0; var depots = 0; for (var i = 0; i < _allN; i++) { ref var b = ref _all[i]; if (b.Side != Side.Humans || b.Ruin) continue; if (b.First && KindOf(b) is { } k) first = k.Shown; if (KindOf(b) is { Does: Purpose.Depot } && Minutes(b.Number) is var m && m >= 0) { front += m; depots++; } }
            ui.Text(first == "" ? "Nothing is First. Choose a building and press First." : $"First: {first}.", Ui.Bone, 14);
            ui.Text(depots == 0 ? "Minutes of fighting at the front: nobody has drawn yet." : $"Minutes of fighting at the front: about {front / depots:0}.", depots > 0 && front / depots < 5 ? Red : Green, 15);
            var n = _war.CopyStocks(Side.Humans, _stock); for (var i = 0; i < n; i++) { ref var s = ref _stock[i]; if (s.Has == 0 && s.In == 0 && s.Out == 0) continue; ui.Text($"{_war.NameOf(s.Good)}: {s.Ready} ready of {s.Most} room ({s.Has} in all)    +{s.In:0.#} / -{s.Out:0.#} a minute", s.Out > s.In && s.Ready < (s.Out - s.In) * 5 ? Amber : Ui.Bone, 14); }
            if (_linesN == 0) ui.Text("No lines yet. Build a depot: trucks fill it by themselves.", Ui.Dim, 13); for (var i = 0; i < _linesN; i++) Line(ui, _lines[i]);
        }
        ui.EndPanel();
    }

    /// <summary>The last things worth hearing. A click goes there; Home does the same, one after another.</summary>
    private void Alerts(PlayContext c, IUi ui)
    {
        if (_newsN == 0) return; const float wide = 360; /* it ends above the strip of squads and its line of help, and scrolls */ if (ui.Panel("alerts", "Alerts (Home goes there)", new Vector2(ui.Size.X - wide - 164, ui.Size.Y - 280), new Vector2(wide, 108)))
        {
            for (int i = 0, shown = 0; i < _newsN && shown < 5; i++)
            {
                var n = _news[i]; var twice = false; for (var j = 0; j < i; j++) twice |= _news[j].Words == n.Words; if (twice) continue; shown++; /* the same words once: the newest */ var ago = (_war!.Tick - n.Tick) / ISimView.TicksPerSecond; var ink = n.Kind switch { NewsKind.Alarm => Red, NewsKind.Bad => Amber, NewsKind.Good => Green, _ => Ui.Bone };
                var words = $"{(ago < 60 ? $"{ago} s" : $"{ago / 60} min")}  {n.Words}"; ui.Call("alert." + (shown - 1)); if (n.X != 0 || n.Z != 0) { if (ui.Button(words, wide - 24)) { c.Go(new Vector2(n.X, n.Z), Math.Clamp(c.Camera.ViewWidthMetres, 90, 220)); c.Deeds.Did("alert"); } } else ui.Text(words, ink, 13);
            }
        }
        ui.EndPanel();
    }

    public void Dispose() { }
}
