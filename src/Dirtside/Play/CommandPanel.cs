using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// Build 5, item 4 and item 24; v0.1.1 A3.3 (the owner: every unit kind its own panel, listing what it can do, as other RTS games do): the command panel at the bottom right. A grid,
// three buttons to a row, each with its key in the corner; each kind its own buttons (RowOf, the table in docs/CONTRACTS.md). The header is only the name. No Back button: clicking off
// the unit closes it. v0.3.3 (v033-panel, H05): switches (stances, formations, crate kinds, the Ox's shells) are not orders: they sit on slim rows under the grid, behind a hairline. With riflemen or Engineers in hand a small profile card per man
// stands above the grid (his job, rank, health, ammunition, kit). The Build menu (WarBar.cs) opens above the whole block, its width, growing upward, each builder its own list.
// Stand-ins only: plain boxes, colours and letters. Numbers: data/interface.json "profile".
public sealed partial class Commands
{
    /// <summary>What the panel stands for, by what is in hand (several kinds: the first of these).</summary>
    /// <summary>v0.1.1 (A3.3): every unit kind its own panel. Tank: the battle tank (the Ox); GunTank: the howitzer tank. Truck: the transport (owed-window; v0.1.2 the CX-12 Troop Transport).</summary>
    public enum PanelKind { None, Engineers, Plough, Workers, Squad, /* v0.3.9 (v039-medics): a Medic team */ Medics, Sower, Tank, GunTank, Guns, /* v0.1.1 (owed-window): cargo trucks; v0.1.2 the CX-12 Troop Transport */ Truck,
        /* v0.3.2 (playtest, G28): the spotlight's row is gone: a spotlight is a building, and its Point and Sweep are its building panel's (WarPanels) */
        /* v0.2.1 (v021-bugui): a household of the Hive, in a war played as the bugs */ Nest,
        /* v0.3.3 (contract; v033-bomber): a flight of Mourners (GroupInfo.Flight), in a war played as the bugs */ Flight }

    private static readonly (string Deed, string Says)[] Buttons = [("move", "Move"), ("attack", "Attack"), ("stop", "Stop"), ("hold", "Hold"), ("holdfire", "Hold fire"), ("patrol", "Patrol"), ("back", "Fall back")];
    private static readonly (string Name, string Says, Formation? Shape, string Deed, string Icon)[] Rows = [("auto", "Auto", null, "", "formation.auto"), ("line", "Line", Formation.Line, "line", "formation.line"), ("loose", "Loose", Formation.Loose, "loose", "formation.loose"), ("column", "Column", Formation.Column, "column", "formation.column"), ("ring", "Ring", Formation.Ring, "ring", "formation.ring")];
    /// <summary>v0.3.2 (playtest, item 9): the formation buttons' names (made once), and their key tips ("Key: Z"), made again only when a key changes.</summary>
    private static readonly string[] RowNames = [.. Rows.Select(r => "formation." + r.Name)]; private readonly string[] _rowKeys = new string[8], _rowTips = new string[8];
    /// <summary>For the tests: the formation row's icons on the sheet (v0.1.1, cards: an icon beside each word).</summary>
    public static string[] FormationIcons => Rows.Select(r => r.Icon).ToArray();
    private static readonly string[] Lit = Rows.Select(r => "[" + r.Says + "]").ToArray();
    /// <summary>One grid button: its tutorial name, its words, the deed of its key (for the corner), or a fixed key.</summary>
    private readonly record struct Cell(string Name, string Says, string Key);
    private static readonly Cell CMove = new("order.move", "Move", "move"), CAttack = new("order.attack", "Attack move", "attack"), CStop = new("order.stop", "Stop", "stop"), CHoldIt = new("order.hold", "Hold", "hold"),
        CBuildIt = new("order.build", "Build", "build") /* v0.3.3 (v033-panel, H05): one Build on B for every builder; a squad's opens its list with the trench line in hand (Trench is gone) */, CFire = new("order.firemission", "Fire", "artillery") /* v0.3.3 (v033-panel): one word, Fire, for G everywhere (the Sower's icon keeps its name) */, CBack = new("order.back", "Fall back", "back"),
        CHoldFire = new("order.holdfire", "Hold fire", "holdfire"), CPatrol = new("order.patrol", "Patrol", "patrol"), CJoin = new("order.join", "Join", "join"), CSplit = new("order.part", "Split", "part"),
        CAide = new("order.commander", "Commander", ""), CUndo = new("order.deconstruct", "Deconstruct", "deconstruct"), CShells = new("order.fire", "Fire", "artillery");
    // v0.1.2 (C0): each sends its contract order (Orders.cs); the rules refuse it silently until the track named lands. Key "-": none (a panel button only).
    private static readonly Cell CEntrench = new("order.entrench", "Entrench", "entrench"), CStand = new("order.stand", "Stand", "stance.stand"), CCrouch = new("order.crouch", "Crouch", "stance.crouch"),
        CProne = new("order.prone", "Lie down", "stance.prone"), CGetCrate = new("order.getcrate", "Get crate", "getcrate"), CUnload = new("order.unload", "Unload", "unload"),
        CTakeAmmo = new("crate.takes.ammo", "Cartridges", "-"), CTakeShells = new("crate.takes.shells", "Shells", "-"), CTakeRockets = new("crate.takes.rockets", "Rockets", "-"),
        CReverse = new("order.reverse", "Reverse", "reverse"), CFace = new("order.face", "Face", "-"), CPackUp = new("order.packup", "Pack up", "packup"), CSetUp = new("order.setup", "Set up", "-"),
        CTow = new("order.tow", "Tow", "tow");
    /// <summary>v0.3.5 (v035-raid, C17): Take alive, then a click on a bug Warren: the squad clears it and its men carry a young home (CommandsCrates.cs). A panel button only.</summary>
    private static readonly Cell CTakeAlive = new("order.take_alive", "Take alive", "-");
    // v0.3.2 (v032-guns, G04, G21): the guns' Walk and Hold line (their keys work while aiming: Z C V), the Sower's and the howitzer tank's Hold line, the Ox's three shell kinds (switches, lit
    // while its crew load that kind; the lit one again: back to the crew's choice). Not orders to men: the guns' and the Ox's own settings, as the crate switches are.
    private static readonly Cell CWalk = new("order.walk", "Walk", "aim.walk"), CHoldLine = new("order.holdline", "Hold line", "aim.hold"),
        CShellPierce = new("order.shell_pierce", "Piercing", "-"), CShellBlast = new("order.shell_blast", "Blast", "-"), CShellSmoke = new("order.shell_smoke", "Smoke", "-");
    // v0.2.1 (v021-bugui): a household's own orders in a war played as the bugs (contract C): grow a Beadle for it, found a colony on a found field, dig a tunnel, back to the swarm.
    // Their words are the bugs' (bug_names.json "button.psybug"...), the words here behind them. Panel buttons only.
    // v0.3.2 (v032-workers): labourers back to the automatic share (G02); the Mend box for Engineers and the Construction Vehicle (G24). Panel buttons only.
    private static readonly Cell CWork = new("order.work", "Back to work", "-"), CMend = new("order.mend", "Mend", "mend") /* v0.3.4 (v034-hand, B29): K */;
    private static readonly Cell CSleep = new("order.sleep", "Back to the ship", "-"); // v0.3.4 (v034-stores, B28): the labourers in hand walk back to the ship and are gone (Labour Dir 4); no key
    private static readonly Cell CPsybug = new("order.psybug", "Add a Beadle", "-"), CFound = new("order.found", "Found here", "-"), CDig = new("order.dig", "Dig", "-"), CSwarm = new("order.swarm", "Back to the swarm", "-"), CChrism = new("order.chrism", "Add a Medbug", "-"); // v0.3.1 (v031-medbug): the bugs' word is "Add a Chrism"
    private static readonly Cell CSummon = new("order.summon", "Summon", "-"); // v0.3.2 (v032-bugs, G05): one of its Beadles summons a household up through the ground (the bugs' word: bug_names.json button.summon)
    // v0.3.3 (contract; v033-pit, H06): grow a Lych for the household; send one of its Lychs to lie in wait (then a click on the ground: CommandsV033.cs PitArm). Panel buttons only, no keys.
    private static readonly Cell CLych = new("order.lych", "Grow a Lych", "-"), CPit = new("order.pit", "Lie in wait", "-");
    /// <summary>v0.3.3 (v033-panel, H05): an empty cell, so Move and Stop keep their places on a panel that has no Attack move (the Construction Vehicle, the transport).</summary>
    private static readonly Cell CGap = new("", "", "-");

    /// <summary>A3.3 (the owner: every unit kind its own panel, listing what it can do): the buttons of each kind, in order, three to a row (docs/CONTRACTS.md, the command panel table).
    /// v0.1.2 (C0): the rows laid out once for every track (crates, entrench, drive, artillery, defences); each track wires its own.
    /// v0.3.3 (v033-panel, H05), the rules for every panel, so an order keeps its place on every panel:
    /// 1. Row 1 is Move | Attack move | Stop; a kind without one leaves that cell empty (CGap), so Move and Stop never move.
    /// 2. Then Hold | Hold fire | Patrol, then Fall back, in that order, for every kind that has them.
    /// 3. Then the kind's own main deed: Build for builders, Fire for guns and gun vehicles; then the rest.
    /// 4. Switches (stance, crate kinds, the Ox's shells, formations) are never grid buttons: they sit on the slim rows under the grid (<see cref="SwitchRowsOf"/>).
    /// 5. One word, Fire, for G everywhere. Words stay on every button (the owner, v0.1.1).
    /// The household's and the flight's rows are the bugs' own (v0.2.1, v0.3.3 contract) and stay as they were.</summary>
    private static Cell[] RowOf(PanelKind kind) => kind switch
    {
        PanelKind.Squad => [CMove, CAttack, CStop, CHoldIt, CHoldFire, CPatrol, CBack, CBuildIt, CEntrench, CGetCrate, CUnload, CJoin, CSplit, CAide, CTakeAlive], // v0.3.3 (v033-panel): 14, was 21; the stances and crate kinds are switch rows; v0.3.5 (v035-raid): row 5's right cell is Take alive
        PanelKind.Engineers => [CMove, CAttack, CStop, CHoldIt, CBuildIt, CUndo, CEntrench, CMend], // v0.3.2 (v032-workers, G24): the Mend box
        PanelKind.Medics => [CMove, CAttack, CStop, CHoldIt, CHoldFire, CPatrol, CBack, CJoin, CSplit], // v0.3.9 (v039-medics): a man to help is a right click on him
        PanelKind.Plough => [CMove, CGap, CStop, CHoldIt, CBuildIt, CUndo, CReverse, CTow, CMend], // v0.3.3 (v033-panel): Stop in its row-1 place
        PanelKind.Workers => [CBuildIt, CUndo, CWork, CSleep], // v0.3.2 (v032-workers, G02): a right click sends them; Back to work gives them to the automatic share again
        PanelKind.Sower => [CMove, CAttack, CStop, CHoldIt, CHoldFire, CPatrol, CBack, CFire, CHoldLine, CFace, CReverse], // v0.3.2 (v032-guns): its Hold line; v0.3.3 (v033-panel): Fire first of its own
        PanelKind.Tank => [CMove, CAttack, CStop, CHoldIt, CHoldFire, CPatrol, CBack, CShells, CFace, CReverse, CTow], // v0.1.2 (armour W4): the Ox fires at a spot; v0.3.3 (v033-panel): its shell kinds are a switch row
        PanelKind.GunTank => [CMove, CAttack, CStop, CHoldIt, CHoldFire, CPatrol, CBack, CShells, CHoldLine, CFace, CReverse], // v0.3.2: its Hold line; v0.3.3 (v033-panel): Fire first of its own
        PanelKind.Guns => [CShells, CWalk, CHoldLine, CStop, CHoldFire, CPackUp, CSetUp], // v0.3.2 (v032-guns): Walk and Hold line
        PanelKind.Truck => [CMove, CGap, CStop, CUnload, CReverse, CFace, CTow], // v0.1.2 (drive W3): Face for a stopped transport // v0.1.2 (artillery W2): Tow on the vehicles with a hitch (war.json guns.towBy); v0.3.3 (v033-panel): Stop in its row-1 place
        PanelKind.Nest => [CMove, CAttack, CStop, CHoldIt, CPatrol, CBack, CPsybug, CChrism, CSummon, CFound, CDig, CSwarm, CLych, CPit], // v0.2.1 (v021-bugui); v0.3.2 (v032-bugs): Patrol, Summon; v0.3.3 (contract; v033-pit): Grow a Lych, Lie in wait
        PanelKind.Flight => [CMove, CAttack, CStop, CPatrol, CBack], // v0.3.3 (contract; v033-bomber): a flight lands where it is sent, raids, flies a round, lands where it is, goes home
        _ => [],
    };
    // v0.3.3 (v033-panel, H05): the switch rows under the grid, made once. The formations are a row of their own (Rows, drawn wider than a cell).
    private static readonly Cell[] StanceRow = [CStand, CCrouch, CProne], CrateRow = [CTakeAmmo, CTakeShells, CTakeRockets], ShellRow = [CShellPierce, CShellBlast, CShellSmoke];
    /// <summary>v0.3.3 (v033-panel, H05): how many switch rows a kind's panel has under its grid: the rifle squad three (stance, formations, crate kinds), the Ox one (its shells).</summary>
    private static int SwitchRowsOf(PanelKind kind) => kind switch { PanelKind.Squad => 3, PanelKind.Tank => 1, _ => 0 };
    private static readonly Cell[][] Rows_ = Enum.GetValues<PanelKind>().Select(RowOf).ToArray();
    /// <summary>For the tests: the buttons' names of a kind's panel, in order.</summary>
    public static string[] ButtonsOf(PanelKind kind) => RowOf(kind).Where(c => c.Name != "").Select(c => c.Name).ToArray();
    /// <summary>For the tests (v0.1.1b, note 5): the words on a kind's buttons, in order, and the formation row's.</summary>
    public static string[] WordsOf(PanelKind kind) => [.. RowOf(kind).Where(c => c.Name != "").Select(c => c.Says)];
    /// <summary>v0.3.3 (v033-panel, H05): for later checks: the names of a kind's switches under its grid, in order (the formation row's are <see cref="FormationIcons"/>).</summary>
    public static string[] SwitchesOf(PanelKind kind) => kind switch { PanelKind.Squad => [.. StanceRow.Select(c => c.Name), .. CrateRow.Select(c => c.Name)], PanelKind.Tank => [.. ShellRow.Select(c => c.Name)], _ => [] };
    public static string[] FormationWords => [.. Rows.Select(r => r.Says)];
    /// <summary>For the tests: the room for a grid button's words, in points (its width less the icon and the margins, as Ui.IconButton lays it out).</summary>
    public static float ButtonRoom => CellWide - (MathF.Round(UiStyle.Row * 0.72f) + 7) - 3;
    // v0.1.1b (tutorial-run notes 5 and 10): three buttons to a row, wide enough for every word whole ("Attack move", "Deconstruct", "Back to work"); the panel's height is worked out
    // from its rows, not taken from the last frame, and the whole block (the men's cards above it too) is kept inside the window at every size.
    private const float PanelWide = 4 * 92 + 22, CornerRight = 164; private const int Across = 3;
    private static readonly float CellWide = MathF.Floor((PanelWide - 2 * UiStyle.Pad - (Across - 1) * 7) / Across);
    private PanelKind _kind; private bool _engineerIn; private float _kindAt = -9; private readonly byte[] _vehicle = new byte[512]; private readonly int[] _rideGroup = new int[256], _rideBody = new int[256]; private int _ridePairs; /* v0.3.2 (v032-guns): the pairs found, for OxWant */

    /// <summary>What the panel stands for now (for the tests and the build bar).</summary>
    public PanelKind Panel => _kind;

    /// <summary>The panel's kind from what is in hand: workers, else the first kind found among the groups (Engineers before a Plough before rifles before vehicles before guns).</summary>
    private PanelKind KindNow(PlayContext c)
    {
        if (_truckN > 0) return PanelKind.Truck; if (_workers) return PanelKind.Workers; if (_chosen.Count == 0) return PanelKind.None; var best = PanelKind.None;
        for (var i = 0; i < _n; i++)
        {
            if (!_chosen.Contains(_g[i].Number)) continue; var k = _g[i].Kind switch { GroupKind.Engineers => PanelKind.Engineers, GroupKind.Plough => PanelKind.Plough, GroupKind.Squad => PanelKind.Squad, GroupKind.Medics => PanelKind.Medics, GroupKind.Vehicle => VehicleOf(c, _g[i].Number) switch { 1 => PanelKind.Sower, 2 => PanelKind.GunTank, _ => PanelKind.Tank }, GroupKind.Howitzers or GroupKind.Mortars => PanelKind.Guns, GroupKind.Household when BugUi.Playing(c) => _g[i].Flight ? PanelKind.Flight : PanelKind.Nest, /* v0.3.3 (contract; v033-bomber) */ _ => PanelKind.None };
            if (k != PanelKind.None && (best == PanelKind.None || k < best)) best = k;
        }
        return best;
    }

    /// <summary>What kind of vehicle a vehicle group drives: 1 the Sower (the gun truck's truck), 2 the howitzer tank, 3 the Ox; 0 not known. Found from the body its crew ride, twice a second.</summary>
    private byte VehicleOf(PlayContext c, int group)
    {
        if ((uint)group >= (uint)_vehicle.Length) return 0; if (_now - _kindAt < 0.5f) return _vehicle[group]; _kindAt = _now; Array.Clear(_vehicle); var n = 0;
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (n == _rideGroup.Length || b.Side != Side.Humans || b.Where != 4 || b.Within < 0 || b.Act == Act.Dead || c.Battle.GroupOf(b.Id) is not (>= 0 and < 512 and var g) || Find(g) is not (>= 0 and var i) || _g[i].Kind != GroupKind.Vehicle) continue;
            _rideGroup[n] = g; _rideBody[n++] = b.Within;
        }
        _ridePairs = n;
        if (n > 0) foreach (ref readonly var v in c.Battle.Bodies) { var k = Array.IndexOf(_rideBody, v.Id, 0, n); if (k >= 0) _vehicle[_rideGroup[k]] = c.Battle.Kinds[v.Kind].Name switch { "truck" => 1, "howitzer_tank" => 2, "battle_tank" => 3, "thatch" => 4 /* v0.3.4 (v034-thatch) */, _ => 0 }; }
        return _vehicle[group];
    }
    private string VehicleName(PlayContext c, in GroupInfo g) => VehicleOf(c, g.Number) switch { 1 => $"Sower {g.Number + 1}", 2 => $"Howitzer tank {g.Number + 1}", 3 => $"Ox {g.Number + 1}", 4 => $"Thatch {g.Number + 1}" /* v0.3.4 (v034-thatch) */, _ => NameOf(g) };

    /// <summary>The header: only the name (the owner: no reach, no counts).</summary>
    private string _header = ""; private int _headerKey = int.MinValue;
    private string Header(PlayContext c)
    {
        if (_truckN > 0) return TruckHeader(c); // v0.1.1 (owed-window)
        var key = _workers ? -7 - _handsN : _chosenWas * 31 + _menN; if (key == _headerKey) return _header; _headerKey = key;
        if (_workers) return _header = "Labourers: " + Num(_handsN); /* v0.3.2 (v032-workers): how many are in hand */ var first = -1; var many = 0; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number)) { if (first < 0) first = i; many++; }
        if (first < 0) return _header = ""; var name = _g[first].Kind switch { GroupKind.Vehicle => VehicleName(c, _g[first]), GroupKind.Household when _kind == PanelKind.Nest => BugUi.Word("place.nest", "Household"), GroupKind.Household when _kind == PanelKind.Flight => BugUi.Word("place.flight", "Flight"), /* v0.3.3 (contract; v033-bomber) */ _ => NameOf(_g[first]) }; // v0.2.1: the bugs' own word // Engineers: "Engineer team N" (note 10)
        if (_menN > 0 && many == 1) return _header = _menN == 1 ? $"One man of {name}" : $"{_menN} men of {name}"; // v0.1.8 (ui, item 9): part of a squad in hand
        return _header = many > 1 ? $"{name} and {many - 1} more" : name;
    }

    /// <summary>Every frame: the builder the panel stands for, for the build bar (PlayContext.Builder).</summary>
    private void Builder(PlayContext c)
    {
        _kind = KindNow(c); _engineerIn = false; if (_kind == PanelKind.Squad) foreach (ref readonly var b in c.Battle.Bodies) if (b.Role == RoleEngineer && b.Side == Side.Humans && b.Act != Act.Dead && _chosen.Contains(c.Battle.GroupOf(b.Id)) && (_menN == 0 || ManAt(b.Id) >= 0)) { _engineerIn = true; break; }
        c.Builder = _kind switch { PanelKind.Engineers => "engineers", PanelKind.Plough => "plough", PanelKind.Workers => "workers", PanelKind.Squad => "squad", _ => "" };
    }
    private const int RoleEngineer = 13; // Battle/State.cs Role.Engineer

    private Vector2 _blockAt, _blockSize; private bool _panelShown;

    private void DrawPanel(PlayContext c, IUi ui)
    {
        _panelShown = false; if (c.MapOpen || c.Direct != DirectView.None || _kind == PanelKind.None) return;
        var row = Rows_[(int)_kind]; var switches = SwitchRowsOf(_kind); var tall = PanelTall(row.Length, switches, _kind == PanelKind.Nest); /* v0.2.1: a household's Beadle line under its grid */ var top = UiStyle.TopBar + 8; // v0.1.1b (note 10): its own height, from its rows
        var at = new Vector2(MathF.Max(0, ui.Size.X - CornerRight - PanelWide), MathF.Max(top, ui.Size.Y - 8 - tall)); var cards = CardsLayout(c, at.Y - 4 - top); // the men's cards get only the room above it
        var machines = MachinesLayout(c, at.Y - 4 - top - (cards.Y > 0 ? cards.Y + 4 : 0)); // v0.1.2 (rtsui, gap 34): the machine cards above the men's
        _blockAt = new Vector2(at.X, at.Y - (cards.Y > 0 ? cards.Y + 4 : 0) - (machines > 0 ? machines + 4 : 0)); _blockSize = new Vector2(PanelWide, at.Y + tall - _blockAt.Y); _panelShown = true; ui.Call("orders.block", _blockAt, _blockSize); c.Labels.Keep(_blockAt, _blockSize);
        if (machines > 0) DrawMachines(c, ui, _blockAt); if (cards.Y > 0) DrawCards(c, ui, _blockAt + new Vector2(0, machines > 0 ? machines + 4 : 0));
        if (ui.Panel("orders", "", at, new Vector2(PanelWide, MathF.Min(tall, ui.Size.Y - 8 - at.Y)), false))
        {
            ui.Text(Header(c), Ui.Bone, 16); var holds = HoldsFireNow();
            for (var k = 0; k < row.Length; k++) Grid(c, ui, row[k], Off(c, row[k]), k % Across != 0, row[k].Name == "order.holdfire" && holds || NestLit(row[k].Name) || GunsLit(c, row[k].Name)); // v0.3.2 (v032-guns): the shape in hand; v0.3.3 (v033-panel): the stances, crate kinds and shells are switches now (below)
            if (_kind == PanelKind.Nest) { ui.Space(2); NestLine(c, ui); } // v0.2.1 (v021-bugui): its Beadles, and what one costs
            if (switches > 0) // v0.3.3 (v033-panel, H05): the switch rows, behind a hairline, lighter than the orders
            {
                if (ui is Ui ru) ru.Rule(Look.CommandPanel.SwitchLine); else ui.Space(5);
                if (_kind == PanelKind.Squad)
                {
                    var stance = StanceNow(); SwitchRow(c, ui, StanceRow, stance); // v0.1.2: the stance set is lit
                    FormationRow(c, ui); // A3.3: the formations; each as wide as its word needs, the rest shared (note 5: "Column" whole)
                    SwitchRow(c, ui, CrateRow, -1); // crates W2: a crate kind lit while it is on; for the next Get crate and the crate carried now
                }
                else if (_kind == PanelKind.Tank) SwitchRow(c, ui, ShellRow, -1); // v0.3.2 (v032-guns): the Ox's shell kind its crew load
            }
        }
        ui.EndPanel(); if (ui is Ui u) { Corners(c, ui, u); if (_kind == PanelKind.Squad) SwitchTips(c, ui, u); }
    }

    /// <summary>v0.3.3 (v033-panel, H05): one row of three switches, each as wide as a grid cell, the lit one underlined. A press acts as the grid's button of that name did.</summary>
    private void SwitchRow(PlayContext c, IUi ui, Cell[] row, int stance)
    {
        for (var k = 0; k < row.Length; k++)
        {
            if (k > 0) ui.SameLine(); var cell = row[k]; var off = Off(c, cell); ui.Call(cell.Name);
            if (ui is Ui u ? u.SwitchButton(cell.Name, cell.Says, CellWide, SwitchLit(c, cell.Name, stance), off) : ui.Button(cell.Says, CellWide, off)) PressCell(c, cell.Name);
        }
    }
    /// <summary>A switch lit: the stance every group in hand was set to (stance: StanceNow, -1 none), a crate kind that is on, the Ox's shell kind.</summary>
    private bool SwitchLit(PlayContext c, string name, int stance) => stance >= 0 && name == StanceCells[stance] || TakesLit(name) || GunsLit(c, name);
    /// <summary>The formation row: rifle squads (A3.3). The lit one again: Auto.</summary>
    private void FormationRow(PlayContext c, IUi ui)
    {
        var widths = FormationWidths(ui); for (var i = 0; i < Rows.Length; i++)
        {
            if (i > 0) ui.SameLine(); ui.Call(RowNames[i]); var lit = _shape == Rows[i].Shape; if (ui is Ui fu ? fu.SwitchButton(Rows[i].Icon, Rows[i].Says, widths[i], lit) : ui.Button(lit ? Lit[i] : Rows[i].Says, widths[i])) { if (!Loose(c)) continue; if (Rows[i].Shape is null) { if (_shape is { } s) Form(c, s); } else Form(c, Rows[i].Shape); }
        }
    }

    /// <summary>v0.3.2 (playtest, item 9); v0.3.3 (v033-panel, H05): a switch with a key (the stances, the formations) shows it on hover ("Key: Z"); its key is never drawn in its corner.
    /// The crate and shell switches have no key. Nothing else is said.</summary>
    private void SwitchTips(PlayContext c, IUi ui, Ui u)
    {
        for (var i = 0; i < KeyedSwitches.Length && i < _rowTips.Length; i++)
        {
            var (name, deed) = KeyedSwitches[i]; var key = c.Map[deed]; if (!ReferenceEquals(key, _rowKeys[i])) { _rowKeys[i] = key; _rowTips[i] = "Key: " + KeyMap.Shown(key); }
            if (u.Where(name, out var p)) ui.Hint(p.At, p.Size, _rowTips[i]);
        }
    }
    /// <summary>The switches that have a key: their name on the panel and their deed (KeyMap.All).</summary>
    private static readonly (string Name, string Deed)[] KeyedSwitches = [("order.stand", "stance.stand"), ("order.crouch", "stance.crouch"), ("order.prone", "stance.prone"), ("formation.line", "line"), ("formation.loose", "loose"), ("formation.column", "column"), ("formation.ring", "ring")];

    /// <summary>v0.1.1b (note 10): the panel's height from its rows: the name's line, the grid (three to a row; an empty cell counts), the hairline and the switch rows, the household's
    /// line. A little more than it takes, never less, so nothing hangs below the window and nothing waits a frame to find its place. v0.3.3 (v033-panel): the one height function.</summary>
    private static float PanelTall(int cells, int switchRows, bool nest)
    {
        var rows = (cells + Across - 1) / Across; var name = 16 * UiStyle.TextBody / 15 * 1.35f + UiStyle.Gap; var line = UiStyle.Row + UiStyle.Gap;
        return 2 * UiStyle.Pad + name + rows * line + (switchRows > 0 ? 1 + UiStyle.Gap + switchRows * line : 0) + (nest ? 2 + line : 0) - UiStyle.Gap + 2;
    }
    private readonly float[] _formWide = new float[Rows.Length]; private bool _formMeasured;
    /// <summary>v0.1.1b (note 5): the formation buttons' widths: each its icon and its word, the room left shared out. Measured once.</summary>
    private float[] FormationWidths(IUi ui)
    {
        if (_formMeasured) return _formWide; var inner = PanelWide - 2 * UiStyle.Pad - (Rows.Length - 1) * 7; var need = 0f;
        for (var i = 0; i < Rows.Length; i++) { _formWide[i] = (ui is Ui u ? u.Measure(Rows[i].Says, UiStyle.TextBody) : Rows[i].Says.Length * 8) + MathF.Round(UiStyle.Row * 0.72f) + 7 + 8; need += _formWide[i]; }
        var share = (inner - need) / Rows.Length; for (var i = 0; i < Rows.Length; i++) _formWide[i] = MathF.Floor(share >= 0 ? _formWide[i] + share : _formWide[i] * inner / need);
        _formMeasured = ui is Ui; return _formWide;
    }
    /// <summary>v0.1.1b (note 6): every walking group in hand holds its fire (the Hold fire button is lit).</summary>
    private bool HoldsFireNow()
    {
        var any = false; for (var i = 0; i < _n; i++) { if (!_chosen.Contains(_g[i].Number) || Guns(_g[i])) continue; if (!_g[i].HoldsFire) return false; any = true; } return any;
    }

    /// <summary>v0.3.4 (v034-thatch): a Thatch is among the vehicles in hand (its Fire and shell switches are off: it fires only at flyers, by itself or by hand).</summary>
    private bool ThatchInHand(PlayContext c) { for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Kind == GroupKind.Vehicle && VehicleOf(c, _g[i].Number) == 4) return true; return false; }
    private const string ThatchSkyOnly = "Fires only at flyers";

    /// <summary>Why a button of the panel can't be pressed now, or null.</summary>
    private string? Off(PlayContext c, in Cell cell) => cell.Name switch
    {
        "order.build" when _kind == PanelKind.Squad => _engineerIn ? null : _menN > 0 ? "Needs the squad's engineer: select the whole squad" : "Needs the squad's engineer", // v0.1.8 (ui, item 9): part of a squad in hand says how to get it
        "order.build" or "order.deconstruct" or "order.mend" or "order.sleep" => c.War is null ? "Only in a war" : null,
        "order.entrench" => EntrenchWhy(c), // v0.1.2 (entrench W2): the rules say first (IWar.CanEntrench)
        "order.join" => JoinWhy(), "order.part" => PartWhy(), "order.commander" => !_atWar ? "Only in a war" : null,
        "order.fire" or "order.walk" or "order.holdline" when _kind == PanelKind.Guns => AnyGuns() ? null : "No guns left", // v0.3.2 (v032-guns): Walk and Hold line too
        "order.getcrate" or "order.unload" when _kind == PanelKind.Squad => CrateOff(c, cell.Name), // v0.1.2 (crates W2, CommandsCrates.cs)
        "order.take_alive" when _kind == PanelKind.Squad => TakeOff(c), // v0.3.5 (v035-raid, CommandsCrates.cs)
        "order.fire" or "order.shell_pierce" or "order.shell_blast" or "order.shell_smoke" when _kind == PanelKind.Tank && ThatchInHand(c) => ThatchSkyOnly, // v0.3.4 (v034-thatch): the Thatch's crew fire at flyers by themselves
        _ => null,
    };

    /// <summary>One square-ish grid button; its key is drawn in its corner afterwards. Three to a row. v0.3.3 (v033-panel): an empty cell keeps its room and draws nothing.</summary>
    private void Grid(PlayContext c, IUi ui, in Cell cell, string? off, bool same, bool lit = false)
    {
        if (cell.Name == "") { if (ui is Ui gu) { if (same) ui.SameLine(); gu.Reserve(CellWide, UiStyle.Row); } return; }
        if (same) ui.SameLine(); ui.Call(cell.Name); var says = _kind == PanelKind.Nest ? NestWords(cell.Name, cell.Says) : cell.Says; var pressed = ui is Ui u ? u.IconButton(cell.Name, says, CellWide, off, lit) : ui.Button(says, CellWide, off);
        if (cell.Key == "" && off is null && ui is Ui hu && hu.Where(cell.Name, out var spot)) ui.Hint(spot.At, spot.Size, AideKeyTip); // v0.1.8 (ui, item 6): Ctrl+U in the hover; written in the corner it ran into "Commander"
        if (pressed) PressCell(c, cell.Name); // v0.1.1b (note 6): Hold fire lit while it is on // v0.1.1 (cards, A4.2, the owner): the icon beside the word; the word stays
    }

    /// <summary>v0.3.3 (v033-panel, H05): what a grid button or a switch does when pressed, by its name (the grid and the switch rows share it).</summary>
    private void PressCell(PlayContext c, string name)
    {
        switch (name)
        {
            case "order.move": Do(c, "move", false); break; case "order.attack": Do(c, "attack", false); break; case "order.stop": Do(c, "stop", false); break; case "order.hold": Do(c, "hold", false); break;
            case "order.back": Do(c, "back", false); break; case "order.holdfire": if (_kind == PanelKind.Guns) GunsHold(c); else Do(c, "holdfire", false); break; case "order.patrol": Do(c, "patrol", false); break;
            case "order.fire": if (_kind == PanelKind.Guns) OpenAim(c, AimShape.Field, "order fire"); else FireMission(c); break; /* v0.3.2 (v032-guns): a Field, never the last Walk or Hold */ // guns: draw where the shells fall (as the artillery key); the howitzer tank: a spot
            case "order.join": if (Loose(c)) JoinChosen(c); break; case "order.part": if (Loose(c)) PartChosen(c); break;
            case "order.commander": if (Loose(c)) _aideOpen = !_aideOpen; break;
            case "order.build": if (Loose(c)) c.PanelAsks = "build"; break; case "order.deconstruct": c.PanelAsks = "deconstruct"; break; // v0.3.3 (v033-panel): a squad's Build opens its list with the trench line in hand (WarBar.cs)
            case "order.firemission": FireMission(c); break;
            // v0.3.2 (v032-guns, G04, G21): BattleSim.War.Guns032.cs makes the rules; CommandsWalk.cs the hands
            case "order.walk": OpenAim(c, AimShape.Walk, "order walk"); break;
            case "order.holdline": if (_kind == PanelKind.Guns) OpenAim(c, AimShape.Hold, "order holdline"); else { FireMission(c); _holdArmed = true; c.Deeds.Did("order holdline"); } break; // the Sower, the howitzer tank: their fire click armed as a Hold
            case "order.shell_pierce": ShellClick(c, 1); break; case "order.shell_blast": ShellClick(c, 2); break; case "order.shell_smoke": ShellClick(c, 3); break;
            // v0.1.2 (C0): the contract orders; each track named made its rules (all landed; the old "refused until then" no longer holds).
            case "order.entrench": Do(c, "entrench", false); break; // v0.1.2 (entrench W2): as the key: single men a foxhole each, squads one trench
            case "order.stand": Do(c, "stance.stand", false); break; case "order.crouch": Do(c, "stance.crouch", false); break; case "order.prone": Do(c, "stance.prone", false); break;
            case "order.getcrate": Arm(c, OrderKind.Fetch, "order getcrate"); break; case "order.take_alive": Arm(c, OrderKind.TakeAlive, "order take_alive"); break; /* v0.3.5 (v035-raid): then a click on a bug Warren */ case "order.reverse": Arm(c, OrderKind.Reverse, "order reverse"); break;
            case "order.unload": if (_kind == PanelKind.Truck) GiveChosen(c, OrderKind.Unload, 0, "order unload"); else Arm(c, OrderKind.Unload, "order unload"); break; // one deed, two meanings: everyone out of a transport; a crate set down
            case "crate.takes.ammo": TakesClick(c, 1); break; case "crate.takes.shells": TakesClick(c, 2); break; case "crate.takes.rockets": TakesClick(c, 4); break; // v0.1.2 (crates W2): for the next Get crate and the crate carried now
            case "order.face": if (_truckN > 0) TruckDeed(c, "face"); else Arm(c, OrderKind.Face, "order face"); break; // v0.1.2 (drive W3): then a click: they turn to face it (vehicles too)
            case "order.packup": PackUpChosen(c); break; case "order.setup": SetUpChosen(c); break; // v0.1.2 (artillery W2, CommandsGuns.cs)
            case "order.tow": TowArm(c); break;
            // v0.2.1 (v021-bugui): a household's own orders. The rules answer each at once or say why not (IBugWar.BugWhy, told by BugHands).
            case "order.psybug": GiveEachTold(c, OrderKind.Psybug, 1, "order psybug"); break;
            case "order.chrism": GiveEachTold(c, OrderKind.Chrism, 1, "order chrism"); break; // v0.3.1 (v031-medbug, plan 06 A.9)
            case "order.summon": GiveEachTold(c, OrderKind.Summon, 0, "order summon"); break; // v0.3.2 (v032-bugs, G05)
            case "order.found": BugHands.ArmFound(c, _chosen); break; case "order.dig": BugHands.ArmDig(c, _chosen); break;
            case "order.swarm": GiveEachTold(c, OrderKind.Auto, 0, "order swarm"); break;
            case "order.work": BackToWork(c); break; case "order.mend": MendArm(c); break; case "order.sleep": BackToShip(c); break; /* v0.3.4 (v034-stores, B28) */ // v0.3.2 (v032-workers, CommandsLabour.cs)
            case "order.lych": GiveEachTold(c, OrderKind.Lych, 1, "order lych"); break; case "order.pit": PitArm(c); break; // v0.3.3 (contract; v033-pit, CommandsV033.cs)
        }
    }
    // ---- v0.2.1 (v021-bugui): the household panel's own parts.

    /// <summary>A household's buttons in the bugs' words (bug_names.json "button.psybug"...); the others as they are.</summary>
    private static string NestWords(string name, string says) => name switch
    {
        "order.psybug" => BugUi.Word("button.psybug", says), "order.chrism" => BugUi.Word("button.chrism", says), "order.summon" => BugUi.Word("button.summon", says), "order.lych" => BugUi.Word("button.lych", says), "order.pit" => BugUi.Word("button.pit", says), /* v0.3.3 (contract; v033-pit) */ "order.found" => BugUi.Word("button.found", says), "order.dig" => BugUi.Word("button.dig", says), "order.swarm" => BugUi.Word("button.swarm", says), _ => says,
    };
    /// <summary>Found and Dig lit while they wait for their click.</summary>
    private bool NestLit(string name) { var lit = _kind == PanelKind.Nest && (name == "order.found" && BugHands.ArmedNow == BugHands.Hand.Found || name == "order.dig" && BugHands.ArmedNow is BugHands.Hand.DigFrom or BugHands.Hand.DigTo); if (_kind == PanelKind.Nest) PitLit(name, ref lit); /* v0.3.3 (contract; v033-pit): Lie in wait while it waits for its click */ return lit; }
    private readonly NestNow[] _nestNow = new NestNow[2048]; private int _nestNowN; private float _nestAt = -9; private readonly CostCard.Stock _bugStock = new();
    /// <summary>Under the household's buttons: its Beadles (and those walking to it), and what one more costs, red where the stores are short.</summary>
    private void NestLine(PlayContext c, IUi ui)
    {
        if (c.War is not { } w || c.Battle is not IBugWar b) return; if (_now - _nestAt > 0.5f || _now < _nestAt) { _nestAt = _now; _nestNowN = b.CopyNests(_nestNow); } _bugStock.Refresh(w, Side.Bugs);
        int with = 0, coming = 0, medbugs = 0, medbugsComing = 0; for (var i = 0; i < _nestNowN; i++) if (_chosen.Contains(_nestNow[i].Group)) { with += _nestNow[i].Psybugs; coming += _nestNow[i].Coming; medbugs += _nestNow[i].Chrisms; medbugsComing += _nestNow[i].ChrismsComing; }
        ui.Text(BugPanels.Beadles(with, coming), with > 0 ? Ui.Bone : Ui.Dim, 14); ui.SameLine(); ui.Price(b.PsybugCost, 14, _bugStock.Have);
        ui.Text(BugPanels.Chrisms(medbugs, medbugsComing), medbugs > 0 ? Ui.Bone : Ui.Dim, 14); ui.SameLine(); ui.Price(b.ChrismCost, 14, _bugStock.Have); // v0.3.1 (v031-medbug): its Medbugs and what one more costs
        var joining = 0; for (var i = 0; i < _nestNowN; i++) if (_chosen.Contains(_nestNow[i].Group)) joining += _nestNow[i].Joining; if (joining > 0) ui.Text(BugPanels.Joining(joining), Ui.Bone, 14); // v0.3.1 (v031-regroup): a weak household's bugs walking in
        SnufferLine(ui); // v0.3.10 (v0310-rocket-bug, CommandsSnuffer.cs)
        LychLine(c, ui, b, w); // v0.3.3 (contract; v033-pit): its Lychs (and those below) and what one more costs (CommandsV033.cs)
    }

    /// <summary>v0.1.2 (C0; crates W2): the crate kinds a squad's Get crate takes (a bit each: 1 laser cartridges, 2 shells, 4 rockets), lit on the panel.</summary>
    private int _takes = 7;
    /// <summary>v0.1.2 (C0): a contract order to every chosen group, at once (What as given).</summary>
    private void GiveChosen(PlayContext c, OrderKind kind, int what, string deed) { if (_truckN > 0) { for (var k = 0; k < _truckN; k++) Give(c, new Order(kind, -1, What: what, Man: _trucks[k])); c.Deeds.Did(deed); return; } /* v0.1.2 (drive W3): the transports in hand (Unload) */ for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number)) Give(c, new Order(kind, _g[i].Number, What: what)); c.Deeds.Did(deed); }
    /// <summary>v0.2.1 (v021-bugui): a household order to each chosen household; the first refusal among them is told, with how many were refused when more than one.</summary>
    private void GiveEachTold(PlayContext c, OrderKind kind, int what, string deed)
    {
        string? why = null; var no = 0; for (var i = 0; i < _n; i++) { if (!_chosen.Contains(_g[i].Number)) continue; Give(c, new Order(kind, _g[i].Number, What: what)); if (c.Battle is IBugWar b && b.BugWhy is { Length: > 0 } key) { why ??= key; no++; } }
        c.Deeds.Did(deed); if (why is not null) BugHands.Tell(why, no);
    }
    /// <summary>v0.1.2 (C0): a contract order that wants a place: the next click gives it (as Move does).</summary>
    private void Arm(PlayContext c, OrderKind kind, string deed) { _hand = Hand.Move; _armedKind = kind; _then = false; _saidUntil = 0; c.Deeds.Did(deed); }

    /// <summary>Each grid button's key, small in its top right corner.</summary>
    private void Corners(PlayContext c, IUi ui, Ui u)
    {
        if (_now - _keysAt > 1) { _keysAt = _now; for (var k = 0; k < Cells.Length; k++) _keys[k] = Cells[k].Key is "" or "-" ? "" : KeyMap.Shown(c.Map[Cells[k].Key]); } // the keys can be changed in the menu; "-": a panel button only
        for (var k = 0; k < Cells.Length; k++) { if (_keys[k] == "" || !u.Where(Cells[k].Name, out var p)) continue; /* v0.3.3 (v033-panel): B shows on a squad's Build too */ var key = _keys[k]; ui.TextAt(p.At + new Vector2(p.Size.X - key.Length * 6.2f - 3, -1), key, Ui.Dim, 11); }
    }

    private const string AideKeyTip = "Key: Ctrl+U", FireSaid = "Fire";
    /// <summary>The grid's cells, for their corner keys. v0.3.3 (v033-panel): the switches are not here (their keys show on hover, <see cref="SwitchTips"/>); Trench is gone.</summary>
    private static readonly Cell[] Cells = [CMove, CAttack, CStop, CHoldIt, CBuildIt, CFire, CBack, CHoldFire, CPatrol, CJoin, CSplit, CAide, CUndo, CShells,
        CEntrench, CGetCrate, CUnload, CReverse, CFace, CPackUp, CSetUp, CTow,
        // v0.3.2 (contract): cells with a key go on their own line here, one line per track (v032-guns: CWalk, CHoldLine)
        CWalk, CHoldLine, // v032-guns
        ]; private readonly string[] _keys = new string[64]; // v0.3.2 (contract): room for the new cells

    /// <summary>Guns told Hold fire: they finish what they were told and start no shoot by themselves (the rules' Hold for guns, BattleSim.Fires.cs).</summary>
    private void GunsHold(PlayContext c) { var n = 0; for (var i = 0; i < _n; i++) if (Guns(_g[i]) && _chosen.Contains(_g[i].Number)) { Give(c, new Order(OrderKind.Hold, _g[i].Number)); n++; } if (n > 0) { Say("Hold fire"); c.Deeds.Did("order holdfire"); } } private float _keysAt = -9;

    /// <summary>The Sower's fire mission: the next click (or a dragged line) is where its salvo falls (sower W3 makes the rules).</summary>
    private void FireMission(PlayContext c) { _hand = Hand.Move; _armedKind = OrderKind.FireMission; _then = false; _saidUntil = 0; _holdArmed = _missionSmoke = false; /* v0.3.2 (v032-guns): V or the Hold line button turns it into a Hold */ c.Deeds.Did("order firemission"); }
    private bool OnlySowers(PlayContext c) { var any = false; for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number)) { if (_g[i].Kind != GroupKind.Vehicle || VehicleOf(c, _g[i].Number) is not (1 or 2 or 3)) return false; any = true; } return any; } // v0.1.2 (armour W4): G for the howitzer tank and the Ox too
    /// <summary>The fire mission given: a spot, or a line the salvo walks along.</summary>
    private void SendFireMission(PlayContext c, Vector2 a, Vector2 b)
    {
        if (_holdArmed) { HoldMission(c, a, b); return; } // v0.3.2 (v032-guns, G04): the Sowers and howitzer tanks lay a Hold line (CommandsWalk.cs)
        for (var i = 0; i < _n; i++) if (_chosen.Contains(_g[i].Number) && _g[i].Kind == GroupKind.Vehicle) { var gun = VehicleOf(c, _g[i].Number) is 2 or 3; /* v0.1.2 (armour W4): the Ox takes Fire too */ Give(c, gun ? new Order(_missionSmoke && VehicleOf(c, _g[i].Number) == 3 ? OrderKind.Smoke : OrderKind.Fire /* v0.3.2 (v032-guns): Shift+G, the Ox's smoke rounds */, _g[i].Number, a.X, a.Y, b.X, b.Y, (int)FireSize.Full) : new Order(OrderKind.FireMission, _g[i].Number, a.X, a.Y, b.X, b.Y)); } // the howitzer tank: shells (its rules take Fire)
        _sent = (a + b) / 2; _sentAt = _now; _sentWar = true; Say(FireSaid); // v0.3.3 (v033-panel): one word, Fire, for G everywhere
    }

    // ---- The profile cards (item 24): one small box a man, up to profile.most, then "+n".

    private readonly int[] _cardIds = new int[64]; private int _cardN, _cardAll, _cardPer; private Vector2 _cardAt, _cardSize; private int _cardOver = -1;
    private static readonly string[] Tags = ["RF", "SG", "MD", "MG", "AS", "LN", "CR", "", "", "", "", "", "", "EN", "WK", "DR", "", "FL", "SH", "MK"], Jobs = ["Rifleman", "Sergeant", "Medic", "Machine gunner", "Gunner's mate", "Launcher", "Crew", "", "", "", "", "", "", "Engineer", "Labourer", "Driver", "", "Flamer", "Short gun", "Marksman"];
    private static readonly Vector4[] JobInk = [new(0.30f, 0.34f, 0.26f, 1), new(0.42f, 0.36f, 0.20f, 1), new(0.55f, 0.55f, 0.58f, 1), new(0.48f, 0.22f, 0.16f, 1), new(0.40f, 0.26f, 0.20f, 1), new(0.46f, 0.30f, 0.12f, 1), new(0.3f, 0.3f, 0.3f, 1)];
    private static Vector4 InkOf(byte role) => role < 7 ? JobInk[role] : role == RoleEngineer ? new Vector4(0.22f, 0.32f, 0.42f, 1) : role >= 17 ? new Vector4(0.44f, 0.20f, 0.30f, 1) : JobInk[6];
    private readonly KitInfo[] _kits = new KitInfo[32]; private int _kitN; private float _kitsAt = -9; private readonly string[] _kitLetters = new string[32];

    /// <summary>Which men get a card now, and the size of the cards' box (0 high: none).</summary>
    private Vector2 CardsLayout(PlayContext c, float room = float.MaxValue)
    {
        _cardN = _cardAll = 0; var look = Look.Profile; var most = Math.Clamp(look.Most, 1, _cardIds.Length);
        if (_menN > 0) { for (var k = 0; k < _menN; k++) { if (_cardN < most) _cardIds[_cardN++] = _men[k]; _cardAll++; } }
        else if (_handsN > 0) { for (var k = 0; k < _handsN; k++) { if (_cardN < most) _cardIds[_cardN++] = _hands[k]; _cardAll++; } } // v0.3.2 (v032-workers): a card a labourer, his load on it
        if (_kind is PanelKind.Squad or PanelKind.Engineers or PanelKind.Medics && _chosen.Count > _partialN)
            foreach (ref readonly var b in c.Battle.Bodies)
            {
                if (b.Side != Side.Humans || b.Act is Act.Dead || c.Battle.GroupOf(b.Id) is not (>= 0 and var g) || !_chosen.Contains(g) || Partial(g) || !ManKind(g)) continue; if (_cardN < most) _cardIds[_cardN++] = b.Id; _cardAll++;
            }
        if (_cardN == 0) return Vector2.Zero; _cardSize = new Vector2(look.Card.Length > 0 ? look.Card[0] : 38, look.Card.Length > 1 ? look.Card[1] : 50); var gap = look.Gap;
        _cardPer = Math.Max(1, (int)((PanelWide - 8 + gap) / (_cardSize.X + gap))); var rows = (_cardN + (_cardAll > _cardN ? 1 : 0) + _cardPer - 1) / _cardPer;
        var fit = (int)((room - 8 + gap) / (_cardSize.Y + gap)); if (fit < 1) { _cardN = 0; return Vector2.Zero; } // v0.1.1b (note 10): only as many rows as there is room for above the panel; the rest is "+n"
        if (rows > fit) { rows = fit; _cardN = Math.Max(0, Math.Min(_cardN, fit * _cardPer - 1)); }
        _totalsShown = c.War is not null && _kind is PanelKind.Squad or PanelKind.Engineers or PanelKind.Medics && room - (rows * (_cardSize.Y + gap) + 8 - gap) > TotalsTall + 4; // v0.1.2 (sergeant W5): the squad's kit, added up
        return new Vector2(PanelWide, rows * (_cardSize.Y + gap) + 8 - gap + (_totalsShown ? TotalsTall : 0));
    }
    private Vector2 CardAt(int k) => _cardAt + new Vector2(4 + k % _cardPer * (_cardSize.X + Look.Profile.Gap), 4 + k / _cardPer * (_cardSize.Y + Look.Profile.Gap));

    private void DrawCards(PlayContext c, IUi ui, Vector2 at)
    {
        _cardAt = at; var h = (_cardN + (_cardAll > _cardN ? 1 : 0) + _cardPer - 1) / _cardPer * (_cardSize.Y + Look.Profile.Gap) + 8 - Look.Profile.Gap; ui.Box(at, new Vector2(PanelWide, h + (_totalsShown ? TotalsTall : 0)), Dark, 4); ui.Call("profile.cards", at, new Vector2(PanelWide, h));
        if (_totalsShown) DrawTotals(c, ui, at + new Vector2(4, h - 2));
        if (c.War is { } w && _now - _kitsAt > 1) { _kitsAt = _now; _kitN = w.CopyKits(_kits); for (var k = 0; k < _kitN; k++) _kitLetters[k] = _kits[k].Shown.Length > 0 ? _kits[k].Shown[..1].ToUpperInvariant() : "?"; }
        for (var k = 0; k < _cardN; k++)
        {
            if (!c.Battle.CopyMan(_cardIds[k], out var man)) continue; var p = CardAt(k); var s = _cardSize; var job = man.Officer ? new Vector4(0.62f, 0.52f, 0.22f, 1) : InkOf(man.Role);
            if (ManAt(_cardIds[k]) >= 0 || _menN == 0) ui.Box(p - new Vector2(1, 1), s + new Vector2(2, 2), man.Broken ? Grey : White with { W = 0.6f }, 3); ui.Box(p, s, job, 3);
            // v0.1.1b (tutorial-run note 4): his job as a picture from the sheet (a rifleman, a medic's stretcher, the machine gun...), not a two-letter code; his job's name is in the tip
            if (man.Role == RoleHand) { HandCard(c, ui, k, p, s, man); continue; } // v0.3.2 (v032-workers): a labourer: his picture, or what he carries and how many
            var pic = MathF.Min(s.X - 10, s.Y * 0.46f); var role = man.Officer ? "card.make.officer" : RolePicture(man.Role);
            if (ui is Ui ru && ru.HasIcon(role)) { ru.Icon(role, p + new Vector2((s.X - pic) / 2, 2), pic); if (!man.Officer && man.Role == RoleSergeant) Chevron(ui, p + new Vector2(s.X - 9, 4)); }
            else ui.TextAt(p + new Vector2(s.X / 2, 3), man.Officer ? "OF" : man.Role < Tags.Length ? Tags[man.Role] : "", White, 13, true); // no sheet (the tests' paper): the letters
            var low = 2 + pic + 2;
            for (var r = 0; r < Math.Min((int)man.Rank, Math.Max(0, Look.Profile.Bars)); r++) ui.Box(p + new Vector2(3, low + r * 3.1f), new Vector2(8, 2.2f), Amber, 0); // rank: the bars on his shoulder (v0.3.9, v039-temper)
            for (int bit = 0, n = 0; bit < _kitN && n < 3; bit++) if ((man.Kit & 1u << bit) != 0) ui.TextAt(p + new Vector2(s.X - 9 - n++ * 8, low - 1), _kitLetters[bit], Quiet, 10);
            Bar(p + new Vector2(3, s.Y - 10), s.X - 6, man.Health, man.Health < 0.35f ? Red : Green); Bar(p + new Vector2(3, s.Y - 5), s.X - 6, man.Ammo, man.Ammo < 0.25f ? Red : White with { W = 0.55f });
            if (k == _cardOver) ui.Hint(p, s, CardWords(c, man));
        }
        if (_cardAll > _cardN) { var p = CardAt(_cardN); if (_moreN != _cardAll - _cardN) { _moreN = _cardAll - _cardN; _more = "+" + Num(_moreN); } ui.TextAt(p + new Vector2(_cardSize.X / 2, _cardSize.Y / 2 - 8), _more, White, 14, true); }
        void Bar(Vector2 p, float wide, float part, Vector4 ink) { ui.Box(p, new Vector2(wide, 3), new Vector4(0.1f, 0.1f, 0.1f, 0.85f)); ui.Box(p, new Vector2(wide * Math.Clamp(part, 0.02f, 1), 3), ink); }
    }

    /// <summary>v0.1.1b (note 4): each job's picture on the icon sheet, by the rules' role: the rifleman's card for riflemen, the kits' pictures for the men who carry them,
    /// a box of rounds for the gunner's mate who feeds the machine gun, the worker for crews and workers, the truck for drivers. The sergeant is a rifleman with a chevron.</summary>
    private static readonly string[] RolePictures = ["card.make.squad", "card.make.squad", "kit.kit_stretcher", "kit.kit_gun", "good.cartridges", "kit.kit_launcher", "mark.crew", "", "", "", "", "", "",
        "card.make.engineers", "card.make.labourers", "card.make.transport", "", "kit.kit_burner", "kit.kit_short_guns", "kit.kit_marksman"];
    private const int RoleSergeant = 1; // Battle/State.cs Role.Sergeant
    private static string RolePicture(byte role) => role < RolePictures.Length && RolePictures[role] != "" ? RolePictures[role] : "card.make.squad";
    /// <summary>A sergeant's chevron: two short strokes, amber, in the card's corner.</summary>
    private static void Chevron(IUi ui, Vector2 at) { ui.Line2(at, at + new Vector2(3, 3), Amber, 1.6f); ui.Line2(at + new Vector2(3, 3), at + new Vector2(6, 0), Amber, 1.6f); ui.Line2(at + new Vector2(0, 3), at + new Vector2(3, 6), Amber, 1.6f); ui.Line2(at + new Vector2(3, 6), at + new Vector2(6, 3), Amber, 1.6f); }

    private string _more = ""; private int _moreN = -1;
    private string _cardWords = ""; private (int Id, int Hp, int Rounds, int Mags, int Level, int Own) _cardWordsOf = (-1, 0, 0, 0, 0, 0);
    private static readonly string[] BarWords = ["", ", one bar", ", two bars", ", three bars", ", four bars"];
    /// <summary>v0.3.9 (v039-temper): what stands out in his temper, "" for an ordinary man. Packed as War/BattleSim.War.Temper.cs says: steadiness x 15 + patience + 1, each 0..14.</summary>
    private static string TemperWords(byte temper)
    {
        if (temper == 0) return ""; int steady = (temper - 1) / 15 - 7, patient = (temper - 1) % 15 - 7; return (steady >= 3 ? ", steady" : steady <= -3 ? ", nervous" : "") + (patient >= 3 ? ", patient" : patient <= -3 ? ", hasty" : "");
    }
    /// <summary>The hover words for the card under the mouse: made again only when he changes.</summary>
    private string CardWords(PlayContext c, in ManInfo m)
    {
        var key = (_cardIds[_cardOver], (int)(m.Health * 100), m.Rounds, m.Mags, (int)m.Level, m.Rank << 8 | m.Temper); if (key == _cardWordsOf) return _cardWords; _cardWordsOf = key;
        var kit = ""; for (var bit = 0; bit < _kitN; bit++) if ((m.Kit & 1u << bit) != 0) kit += (kit == "" ? ", kit: " : ", ") + _kits[bit].Shown.ToLowerInvariant();
        var rank = m.Level switch { 0 => "green", 1 => "seasoned", 2 => "veteran", _ => "hardened" }; var squad = Find(m.Group) is >= 0 and var i ? NameOf(_g[i]) : "no squad";
        return _cardWords = $"{(m.Officer ? "Officer" : m.Role < Jobs.Length ? Jobs[m.Role] : "Soldier")}, {rank}{BarWords[Math.Min((int)m.Rank, 4)]}{TemperWords(m.Temper)}{kit}. Health {(int)(m.Health * 100)}%, shots {m.Rounds}, {m.Mags} {(m.Role == 17 ? "refills" : "cartridges")}, {m.Grenades} grenades. {squad}{(m.Broken ? ". RUNNING" : "")}";
    }

    // ---- v0.1.2 (sergeant W5; B18 3.4): the squad totals strip under the men's cards: what the squads in hand carry, added up (an icon and a count an item, the most first);
    // a click on one shares it out evenly among their men (one Share order a squad). Asked twice a second into fixed arrays.

    private const float TotalsTall = 26, ChipWide = 58; private bool _totalsShown; private float _totalsAt = -9; private readonly int[] _total = new int[64]; private readonly int[] _totalOrder = new int[8]; private int _totalN;
    private readonly KitSlot[] _kitScratch = new KitSlot[32]; private string[] _itemIcons = [], _itemShown = []; private readonly Vector2[] _chipAt = new Vector2[8]; private readonly string[] _chipWords = new string[8]; private readonly int[] _chipWas = new int[8];
    private void Totals(PlayContext c)
    {
        if (_now - _totalsAt < 0.5f || c.War is not { } w) return; _totalsAt = _now; Array.Clear(_total);
        if (_itemIcons.Length == 0 && c.Battle is Dirtside.Sim.Battle.IChanging { Data: { } d }) { var l = d.Items.List ?? []; _itemIcons = new string[l.Length + 1]; _itemShown = new string[l.Length + 1]; _itemIcons[0] = _itemShown[0] = ""; for (var k = 0; k < l.Length; k++) { _itemIcons[k + 1] = KitPanel.Icon(l[k].Name); _itemShown[k + 1] = l[k].Shown; } }
        foreach (ref readonly var b in c.Battle.Bodies)
        {
            if (b.Side != Side.Humans || b.Act is Act.Dead || c.Battle.GroupOf(b.Id) is not (>= 0 and var g) || !_chosen.Contains(g)) continue; var n = w.CopyKit(b.Id, _kitScratch);
            for (var k = 0; k < n; k++) if (_kitScratch[k].Item < _total.Length) _total[_kitScratch[k].Item] += _kitScratch[k].Count;
        }
        _totalN = 0; for (var item = 1; item < _total.Length && _totalN < _totalOrder.Length; item++) if (_total[item] > 0) _totalOrder[_totalN++] = item;
        var room = (int)((PanelWide - 8) / ChipWide); if (_totalN > room) _totalN = room;
    }
    private void DrawTotals(PlayContext c, IUi ui, Vector2 at)
    {
        Totals(c); for (var k = 0; k < _totalN; k++)
        {
            var item = _totalOrder[k]; var p = at + new Vector2(k * ChipWide, 2); _chipAt[k] = p; var over = Vector2.Clamp(_mouse, p, p + new Vector2(ChipWide - 4, TotalsTall - 6)) == _mouse;
            ui.Box(p, new Vector2(ChipWide - 4, TotalsTall - 6), over ? new Vector4(0.2f, 0.18f, 0.14f, 0.95f) : new Vector4(0.09f, 0.09f, 0.085f, 0.9f), 3); if (ui is Ui u) u.Icon(item < _itemIcons.Length ? _itemIcons[item] : "", p + new Vector2(2, 1), TotalsTall - 8);
            if (_chipWas[k] != _total[item] * 64 + item) { _chipWas[k] = _total[item] * 64 + item; _chipWords[k] = _total[item].ToString(System.Globalization.CultureInfo.InvariantCulture); } ui.TextAt(p + new Vector2(TotalsTall - 4, 2), _chipWords[k], Ui.Bone, 13);
            if (over) ui.Hint(p, new Vector2(ChipWide - 4, TotalsTall - 6), item < _itemShown.Length ? _itemShown[item] : "");
        }
    }
    /// <summary>A click on a total: each squad in hand shares that item out among its men.</summary>
    private bool TotalsClick(PlayContext c, PlayInput input)
    {
        if (!_totalsShown || !input.LeftPressed || input.OverPanel) return false; var m = input.Mouse;
        for (var k = 0; k < _totalN; k++) { var p = _chipAt[k]; if (m.X < p.X || m.Y < p.Y || m.X > p.X + ChipWide - 4 || m.Y > p.Y + TotalsTall - 6) continue; var item = _totalOrder[k]; foreach (var g in _chosen) c.Battle.Give(new Order(OrderKind.Share, g, What: item)); c.Deeds.Did("kit share"); _totalsAt = -9; Take(input); return true; }
        return false;
    }

    /// <summary>The mouse on the cards (last frame's places): a click takes only him, Shift+click takes him out. True when it was used up there.</summary>
    /// <summary>v0.3.2 (playtest, item 8): the last plain click on a man's card: where, whom, when (a double click follows him, CONTROLS.md).</summary>
    private Vector2 _cardPress; private int _cardPressId = -1; private float _cardPressAt = -9; private bool _cardPressHand; // join: the remembered card was a labourer's (v032-workers)
    private bool Cards(PlayContext c, PlayInput input)
    {
        _cardOver = -1; if (!_panelShown || _cardN == 0 || input.OverPanel) return false; var m = input.Mouse;
        // v0.3.2 (playtest, item 8; review): the second click of a double click, tested first by the man and the spot of the first: the strip holds only him since then and has moved
        // and shrunk, so the spot may lie on no card (or outside the strip). He is followed whatever is under the mouse now.
        if (input.LeftPressed && !input.Shift && !input.Ctrl && _cardPressId >= 0 && _now - _cardPressAt < DoubleClick && Vector2.Distance(_cardPress, m) < ClickPixels)
        {
            var id = _cardPressId; _cardPressId = -1;
            if (c.Battle.CopyMan(id, out _)) { ClearAll(); if (_cardPressHand) { AddHand(id); _followBody = id; _followGroup = -1; StartFollow(c, FollowingHand); } else { AddMan(id, c.Battle.GroupOf(id)); _clickedMan = id; FollowBody(c, id); } c.Deeds.Did("select card"); }
            _at = null; Take(input); return true;
        }
        if (TotalsClick(c, input)) return true;
        if (m.X < _cardAt.X || m.Y < _cardAt.Y || m.X > _cardAt.X + PanelWide || m.Y > _cardAt.Y + (_cardN + _cardPer) / _cardPer * (_cardSize.Y + Look.Profile.Gap) + 4) return false;
        for (var k = 0; k < _cardN; k++) { var p = CardAt(k); if (m.X >= p.X && m.Y >= p.Y && m.X < p.X + _cardSize.X && m.Y < p.Y + _cardSize.Y) { _cardOver = k; break; } }
        if (input.LeftPressed && _cardOver >= 0 && HandAt(_cardIds[_cardOver]) is >= 0 and var hk) // v0.3.2 (v032-workers): a labourer's card: him only; Shift: out (join: a plain click is remembered for playtest's double click)
        {
            var id = _cardIds[_cardOver]; if (input.Shift || input.Ctrl) { RemoveHandAt(hk); _cardPressId = -1; } else { ClearAll(); AddHand(id); _cardPressId = id; _cardPressHand = true; _cardPress = m; _cardPressAt = _now; }
            c.Deeds.Did("select card"); _at = null; Take(input); return true;
        }
        if (input.LeftPressed && _cardOver >= 0 && input.Ctrl) { Narrow(c, _cardIds[_cardOver], input.Shift); _cardPressId = -1; } /* v0.1.2 (rtsui, gap 29): Ctrl keeps his job, Ctrl+Shift drops it */
        else if (input.LeftPressed && _cardOver >= 0) { var id = _cardIds[_cardOver]; var g = c.Battle.GroupOf(id); _cardPressId = input.Shift ? -1 : id; _cardPressHand = false; _cardPress = m; _cardPressAt = _now; if (input.Shift) { ToMen(c); if (ManAt(id) is >= 0 and var at) RemoveManAt(at); } else { ClearAll(); AddMan(id, g); _clickedMan = id; KitPanel.Opened = true; /* v0.1.2 (sergeant W5): his kit, bottom right (KitPanel.cs) */ } c.Deeds.Did("select card"); }
        _at = null; Take(input); return true;
    }
}
