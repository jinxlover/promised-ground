using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The tutorial (docs/DEMO.md, "The tutorial"): for somebody who has never played an RTS. One step at a time; it waits until the step is done, lights and points at what to click and
/// dims the rest. A wrong click does no harm: the step says again, in other words, what to do. It points only at named things (ui.Call names) and things on the land, and asks the
/// rules whether something stands. Its words are in Comic Sans. Where it stands is saved with the war. It only gives orders that a player could give: hold fire, at the start and once released.
/// </summary>
public sealed class Tutorial : IPlayPart
{
    /// <summary>One step. Point: a name on the window ("build.mine"), or "land:" and what on the land ("land:squad"), or "" for nothing. Done: asked each frame. Next: it has a button instead.
    /// Home: the view glides to the ship when the step begins (v0.1.1, A3 notes 4 and 17). Show: things on the land the view takes in together when it begins, before anything is asked
    /// (v011b note 24; without it, the step's own thing on the land when it isn't on the window); it then stays put. Also: a thing on the land kept lit all through the step (the squad
    /// a crate goes near, the squad being ordered; notes 22 and 31). Keep: the view follows Also when it leaves the window (the squad ordered about, note 31). Zone: the view goes to the
    /// edge of the build zone and the edge is drawn (note 14).</summary>
    private sealed record Step(string Id, string Words, string Again, Func<PlayContext, string> Point, Func<PlayContext, bool> Done, bool Next = false, bool Home = false, string[]? Show = null,
        string? Also = null, bool Keep = false, bool Zone = false);

    private static readonly Vector4 Paper = new(0.93f, 0.90f, 0.80f, 1), Ink = new(0.02f, 0.02f, 0.025f, 1), Light = new(1f, 0.55f, 0.05f, 1), Shade = new(0, 0, 0, 0.55f);
    /// <summary>Where it stands: -1 off or ended. Saved with the war.</summary>
    [Kept] private int _step = -1;
    /// <summary>Our squads hold their fire until the step that explains it. Saved with the war.</summary>
    [Kept] private bool _holding;
    /// <summary>The squad the player picked in the "select" step (or chose last): "the lit squad" of later steps (v011b note 22). Saved with the war.</summary>
    [Kept] private int _squad = -1;
    private readonly List<Step> _steps; private readonly PlayContext _c; private float _now, _againAt = -9, _enteredAt, _doneAt = -1, _keptAt = -9, _drawnAt; private int _entered = -2, _wrong; private long _clicks;
    private Vector3 _focus; private float _yaw, _width; private readonly Dictionary<int, Vector2> _sentFrom = []; private readonly List<Vector4> _holes = []; private Vector2 _pointAt; private bool _pointed, _acted, _slowed, _wantCard, _alone, _manWas;
    /// <summary>Review: where the box stands this step (0 top middle, -1 top left, 1 top right); once aside it stays there, so it never jumps under the mouse (note 36). Orders counted, the
    /// squad kept in view where it stood last looked at.</summary>
    private int _side, _orders; private Vector2 _keptFrom = new(float.NaN);
    /// <summary>v011b note 8: the lit places of last frame (land only), so the box keeps clear of them; NaN: none.</summary>
    private Vector4 _avoid = new(float.NaN), _box = new(float.NaN); private Func<string, float>? _measure;
    /// <summary>v011b note 14: the edge of the build zone, drawn while the step about it is on; where it was looked for.</summary>
    private readonly InfluenceLine _zone = new(); private Vector2 _zoneAt = new(float.NaN); private Func<float, float, float>? _depth;

    public string Name => "Tutorial";
    /// <summary>First, so that a wrong right click is taken before anybody gives an order with it.</summary>
    public int Order => 2;
    /// <summary>The step it is on, by name; "" when it is off.</summary>
    public string Now => _step >= 0 && _step < _steps.Count ? _steps[_step].Id : "";
    public bool On => _step >= 0;
    public int Count => _steps.Count;
    public int At => _step;
    /// <summary>v011b notes 15 and 26: the step offers Next: one of its own, or one already done when it began (it no longer passes by itself, unseen).</summary>
    public bool OffersNext => _step >= 0 && _step < _steps.Count && (_steps[_step].Next || _doneAtStart);

    public Tutorial(PlayContext c)
    {
        _c = c; _steps = Steps(c.Map); _move = _steps.FindIndex(x => x.Id == "move"); if (c.War is not null && c.Setup.Tutorial) { _step = 0; _holding = true; }
    }

    // ---- What it teaches, in this order (docs/DEMO.md)

    /// <summary>The starter kit, lit together in the "kit" step (v011b note 8).</summary>
    private static readonly string[] Base = ["iron", "coal", "hand_furnace", "farm", "ammo_works", "depot"];

    private static List<Step> Steps(KeyMap keys)
    {
        string K(string deed) => KeyMap.Shown(keys[deed]);
        var pan = keys.Wasd ? "W A S D" : "the arrow keys";
        string[] squad = ["squad"];
        return
        [
            new("welcome", "This is your ship, your headquarters. If it falls, you lose. Click Next.", "Click Next in this box.", _ => "land:ship", _ => false, Next: true),
            // v0.1.1 (A3 note 4): Home brings the view back; the key as the player set it.
            new("look", $"Move the view: push the mouse to a screen edge, or press {pan}. {K("ship")}: back to the ship.", "Push the mouse to any screen edge.", _ => "", c => Moved(c) > 25),
            // Note 4: the view glides back to the ship when "look" ends. Note 5: Q and E turn it too.
            new("turn", "Turn the view: hold the middle mouse button and move the mouse, or press Q and E.", "Hold the wheel down and move the mouse, or press Q.", _ => "", c => Turned(c) > 15, Home: true),
            new("zoom", "Roll the mouse wheel to zoom.", "Roll the wheel.", _ => "", c => Zoomed(c)),
            // Note 6: the strip of cards is held up while this step points at it. v011b: the soldiers are shown and lit on the land too.
            new("select", "These are your soldiers. Click their squad's card at the bottom to select the squad.", "Click the squad's card at the bottom of the screen.", c => Lit(c, "squads.strip") ? "squads.strip" : "land:squad", c => Has(c, GroupKind.Squad), Show: squad, Also: "squad"),
            new("move", "Right-click the ground. They walk there.", "Right-click the ground, a little away from them.", _ => "", Sent, Show: squad, Also: "squad"),
            // Item 14: every war starts with the starter kit already built. Show it, then teach the build bar with something it lacks. v011b note 8: the whole base is lit at once, below the box.
            new("kit", "Your starting base: mines on iron and coal, a hand furnace, a farm, an ammunition works and a supply depot. Click Next.", "Click Next in this box.", _ => "land:base", _ => false, Next: true, Show: ["ship", .. Base]),
            // v011b note 9: the Engineers sit in foxholes; their card at the bottom takes the whole team. A click on one of them counts too.
            new("engineers", "These are your Engineers. They build. Click their card at the bottom.", "Click the Engineers' card at the bottom of the screen.", Eng, HasEngineers, Show: ["engineers"], Also: "engineers"),
            new("bar", $"Click Build in their panel at the bottom right, or press {K("build")}.", "With the Engineers selected, click Build in the panel at the bottom right.", Open, Bar),
            // Note 17: "near the ship" moves the view to the ship first. Note 29: a yellow outline waits for goods.
            new("hospital", "Build a hospital: click Hospital, then open ground near the ship. Yellow outline: short of goods.", "Click Hospital, then where the outline is green.", c => Put(c, "hospital"), c => Stands(c, "hospital"), Home: true),
            // Note 21, the owner's words. v011b note 14: one name, "build zone", and its edge is shown.
            new("influence", "The line is the edge of your build zone. Build inside it. When you attempt to build outside of the build zone, you will be alerted. Click Next.", "Click Next in this box.", _ => "", _ => false, Next: true, Zone: true),
            new("wait", "The Engineers build it. Click 16x at the top to speed up time.", "Wait for the hospital. 16x at the top is quicker.", _ => "time.16x", c => Finished(c, "hospital"), Show: ["hospital"]),
            // v011b note 15: the kit's works may already make Rounds; the step waits for the player's own click on it.
            new("recipe", "Click your ammunition works, then Rounds.", "Click the ammunition works on the ground, then Rounds in its panel.", c => Chosen(c, "ammo_works") ? "recipe.rounds" : "land:ammo_works", c => Makes(c, "ammo_works", "Rounds") && Since(c, "recipe rounds") > 0, Show: ["ammo_works"]),
            // Note 23: the name is enough.
            new("deconstruct", "Deconstruct is in the Engineers' panel. Click Next.", "Click Next in this box.", c => HasEngineers(c) ? "order.deconstruct" : Eng(c), _ => false, Next: true),
            new("ship", "Click your ship.", "Click on the big ship.", _ => "land:ship", c => c.War is { } w && c.ChosenBuilding == w.War.Ours, Show: ["ship"]),
            // Note 25: done only when a squad was really ordered; while Rifle squad is grey for want of idle workers, it points at Workers.
            new("squad", "Click Rifle squad. If it is grey, click Workers first.", "In the ship's panel, click Workers, then Rifle squad.", c => c.War is { } w && c.ChosenBuilding == w.War.Ours ? WantsWorkers(c) ? "make.worker" : "make.squad" : "land:ship", c => Since(c, "make squad") > Since(c, "group save")), // Ctrl+number also says "make squad" (Commands.cs): only the ship's button counts
            // A2 2.7 (v0.1.1, no bearers): the kit's supply depot, a crate near the lit squad, the chain in one step, the depot read. v011b note 19: the depot whole on the window.
            new("depot", "This is your supply depot. It holds goods. Click Next.", "Click Next in this box.", _ => "land:depot", _ => false, Next: true, Show: ["depot"]),
            // v011b notes 22 and 24: the view is on the lit squad from the start, and it stays lit while the Engineers, Build and Ammo crate are clicked.
            new("crate", "Build an ammo crate near the lit squad: select the Engineers, click Build, then Ammo crate.", "Engineers, Build, Ammo crate, then a click near the lit squad.", c => Planning(c, "crate") ? "land:squad" : Bar(c) ? "build.crate" : Open(c), c => Stands(c, "crate"), Show: squad, Also: "squad"),
            new("chain", "Workers or belts take ammunition from the works to the supply depot; runners take it on to ammo crates. Click Next.", "Click Next in this box.", c => Phase(c, 3) switch { 0 => "land:ammo_works", 1 => "land:depot", _ => "land:crate" }, _ => false, Next: true, Show: ["ammo_works", "depot", "crate"]),
            new("read", "Click your supply depot.", "Click the supply depot on the ground.", _ => "land:depot", c => Chosen(c, "depot"), Show: ["depot"]),
            // Note 33: the step says "Click Next".
            new("strip", "The top bar shows what you have. Click Next.", "Click Next in this box.", _ => "strip.ammunition", _ => false, Next: true),
            new("box", "A squad low on ammunition shows it over its men. Supply shows what is short. Click Next.", "Click Next in this box.", _ => "panel.supply", _ => false, Next: true),
            // A6 section 5: no hold. v011b note 31: the squad being ordered is on the window, lit, from the start, and the view follows it while it moves.
            new("attack", $"Attack move: select a squad, press {K("attack")}, then click the ground. They fight on the way.", $"Select a squad, press {K("attack")}, then click the ground.", c => Has(c, GroupKind.Squad) ? "order.attack" : "land:squad", c => Since(c, "order attack") > 0, Show: squad, Also: "squad"),
            new("stop", $"Stop: press {K("stop")}.", $"With the squad selected, press {K("stop")}.", c => Has(c, GroupKind.Squad) ? "order.stop" : "land:squad", c => Since(c, "order stop") > 0, Show: squad, Also: "squad", Keep: true),
            new("hold", $"Hold: press {K("hold")}. They stay and fight here.", $"With the squad selected, press {K("hold")}.", c => Has(c, GroupKind.Squad) ? "order.hold" : "land:squad", c => Since(c, "order hold") > 0, Show: squad, Also: "squad", Keep: true),
            new("back", $"Fall back: press {K("back")}. They pull back to cover.", $"With the squad selected, press {K("back")}.", c => Has(c, GroupKind.Squad) ? "order.back" : "land:squad", c => Since(c, "order back") > 0, Show: squad, Also: "squad", Keep: true),
            // v011b note 32: one lesson a step. Shift's queue has its own.
            new("queue", "Hold Shift and right-click two places. They go to one, then the other.", "Select a squad, hold Shift and right-click the ground twice.", c => Has(c, GroupKind.Squad) ? "" : "land:squad", c => Since(c, "order queued") > 0, Show: squad, Also: "squad", Keep: true),
            new("ghosts", "Hold the right button and drag to set where each soldier stands. Let go to send them.", "Select soldiers first, then hold the right button, move the mouse and let go.", c => Has(c, GroupKind.Squad) ? "" : "land:squad", c => Since(c, "ghosts") > 0, Show: squad, Also: "squad", Keep: true),
            new("formations", $"Formations: {K("line")}, {K("loose")}, {K("column")} and {K("ring")}, or the row under the panel. Pick one.", $"With a squad selected, press {K("line")}.", c => Has(c, GroupKind.Squad) ? "formation.line" : "land:squad", c => Since(c, "formation line") + Since(c, "formation loose") + Since(c, "formation column") + Since(c, "formation ring") > 0, Show: squad, Also: "squad", Keep: true),
            // A3.1: a click on one man selects him alone, and only he takes the order. v011b note 38: that is its own step, and it passes when he is ordered.
            new("men", "Click one soldier, then right-click the ground. Only he goes.", "Click one soldier, then right-click the ground.", _ => "land:squad", c => Of(c) is { _alone: true }, Show: squad, Keep: true),
            // v011b note 38: Ctrl+number puts the new squad on that number key (CONTROLS.md 1d); the squad's own name is its own number, so the step promises only the key.
            new("split", "Hold Ctrl and press 1: the soldiers you selected become a new squad. Press 1 to select it again.", "Click one soldier, then hold Ctrl and press 1.", _ => "land:squad", c => Since(c, "make squad") > 0, Show: squad, Keep: true),
            // A6 section 5: a colony fights when shot; the Hive comes later.
            new("hold fire", $"Your squads now shoot at bugs in range. A bug colony fights back when shot; the Hive comes later. Press {K("holdfire")} twice: hold fire on, then off.", $"With a squad selected, press {K("holdfire")} two times.", c => Has(c, GroupKind.Squad) ? "order.holdfire" : "land:squad", c => Since(c, "order holdfire") >= 2, Show: squad, Also: "squad"),
            new("goal", $"Goal: destroy the Hive and keep your ship. The Hive is in the red circle on the small map ({K("map")}: whole map).", "Click Done.", _ => "map.hive", _ => false, Next: true),
        ];
    }

    // ---- What has come true. The camera and the hands are the window's; what stands is the rules'.

    private static Tutorial? Of(PlayContext c) => _current;
    private static Tutorial? _current;
    private static float Moved(PlayContext c) => Of(c) is { } t ? Vector3.Distance(c.Camera.Focus, t._focus) : 0;
    private static float Turned(PlayContext c) { if (Of(c) is not { } t) return 0; var d = MathF.Abs(c.Camera.YawDeg - t._yaw) % 360; return MathF.Min(d, 360 - d); }
    private static bool Zoomed(PlayContext c) => Of(c) is { } t && (c.Camera.ViewWidthMetres > t._width * 1.5f || c.Camera.ViewWidthMetres < t._width / 1.5f);
    private static bool Has(PlayContext c, GroupKind kind) { if (c.Sight is not { } s) return false; foreach (ref readonly var g in s.Groups) if (g.Kind == kind && g.Side == Side.Humans && c.Chosen.Contains(g.Number)) return true; return false; }
    private static bool Bar(PlayContext c) => c.BarOpen || c.Planning >= 0;
    /// <summary>Build 5: the Build button of the panel at the bottom right (Engineers in hand), or the Engineers first.</summary>
    private static string Open(PlayContext c) => HasEngineers(c) ? "order.build" : Eng(c);
    /// <summary>v011b note 9: the Engineers' card at the bottom (the strip is held up for it), or the Engineers on the land while no card of theirs is on the window.</summary>
    private static string Eng(PlayContext c) { if (Of(c) is { } t) t._wantCard = true; return Lit(c, "squads.engineers") ? "squads.engineers" : "land:engineers"; }
    /// <summary>v011b note 9: the Engineers in hand: their team (their card), or one of them clicked alone.</summary>
    private static bool HasEngineers(PlayContext c) => Has(c, GroupKind.Engineers) || c.ChosenMan >= 0 && KindOf(c, c.Battle.GroupOf(c.ChosenMan)) == GroupKind.Engineers;
    private static GroupKind? KindOf(PlayContext c, int group) { if (c.Sight is not { } s || group < 0) return null; foreach (ref readonly var g in s.Groups) if (g.Number == group && g.Side == Side.Humans) return g.Kind; return null; }
    /// <summary>A building to put down: its button in the open menu, else how to open it; nothing while it is in hand.</summary>
    private static string Put(PlayContext c, string kind) => Planning(c, kind) ? "" : Bar(c) ? "build." + kind : Open(c);
    /// <summary>Which of n things is lit, in turn, a few seconds each.</summary>
    private static int Phase(PlayContext c, int n) => Of(c) is { } t ? (int)((t._now - t._enteredAt) / 3f) % n : 0;
    /// <summary>A named thing is on the window now.</summary>
    private static bool Lit(PlayContext c, string name) => Of(c)?._ui is { } ui && ui.Where(name, out _);
    /// <summary>How often the player has done this since the step began.</summary>
    private static int Since(PlayContext c, string deed) => Of(c) is { } t ? c.Deeds.Times(deed) - t._was.GetValueOrDefault(deed) : 0;
    private static readonly string[] Watched = ["make squad", "order move", "order queued", "recipe rounds", "order attack", "order stop", "order hold", "order back", "order holdfire", "ghosts", "formation line", "formation loose", "formation column", "formation ring", "group save"];
    private readonly Dictionary<string, int> _was = [];
    /// <summary>One of our mines stands on (finished: and is built on) the nearest found field of this ore to the ship.</summary>
    private static bool MineOn(PlayContext c, Good good, bool finished = false)
    {
        if (c.Sight is not { } s || Land(c, good == Good.Coal ? "coal" : "iron") is not { } f) return false; var k = KindNumber(c, "mine"); if (k < 0) return false;
        foreach (ref readonly var b in s.Buildings) if (b.Side == Side.Humans && b.Kind == k && !b.Ruin && (!finished || b.Built >= 1) && Vector2.Distance(new(b.X, b.Z), f.At) < f.Radius + 12) return true; return false;
    }
    private static bool Sent(PlayContext c)
    {
        if (c.Sight is not { } s || Of(c) is not { } t) return false; if (c.Deeds.Times("order move") + c.Deeds.Times("order attack") > 0 && t._entered == t._step && c.Deeds.Last.StartsWith("order", StringComparison.Ordinal)) return true;
        foreach (ref readonly var g in s.Groups) if (g.Side == Side.Humans && c.Chosen.Contains(g.Number) && t._sentFrom.TryGetValue(g.Number, out var was) && Vector2.Distance(was, new(g.ToX, g.ToZ)) > 12) return true; return false;
    }
    /// <summary>v0.1.1 (A3 note 25): Rifle squad is grey for want of idle workers.</summary>
    private static bool WantsWorkers(PlayContext c)
    {
        if (c.War is not { } w) return false; foreach (var m in w.Makes) if (m.Name == "squad" && m.Side == Side.Humans) return m.Why.Contains("idle", StringComparison.OrdinalIgnoreCase); return false;
    }
    private static int KindNumber(PlayContext c, string name) { if (c.Sight is not { } s) return -1; for (var i = 0; i < s.Kinds.Count; i++) if (s.Kinds[i].Name == name) return s.Kinds[i].Number; return -1; }
    private static bool Planning(PlayContext c, string name) => c.Planning >= 0 && c.Planning == KindNumber(c, name);
    private static BuildingNow? Ours(PlayContext c, string name, bool finished = false)
    {
        if (c.Sight is not { } s) return null; var k = KindNumber(c, name); if (k < 0) return null; foreach (ref readonly var b in s.Buildings) if (b.Side == Side.Humans && b.Kind == k && !b.Ruin && (!finished || b.Built >= 1)) return b; return null;
    }
    private static bool Stands(PlayContext c, string name) => Ours(c, name) is not null;
    private static bool Finished(PlayContext c, string name) => Ours(c, name, true) is not null;
    private static bool Chosen(PlayContext c, string name) => Ours(c, name) is { } b && c.ChosenBuilding == b.Number;
    private static bool Makes(PlayContext c, string name, string recipe) => Ours(c, name) is { } b && c.Sight is { } s && b.Recipe >= 0 && b.Recipe < s.Recipes.Count && s.Recipes[b.Recipe].Shown == recipe;

    // ---- Each frame

    public void Update(PlayContext c, PlayInput input)
    {
        _now += input.Dt; _current = this; if (_step < 0 || c.War is null) { Commands.HoldStrip = false; return; } if (_step >= _steps.Count) { _step = -1; Commands.HoldStrip = false; return; }
        if (_entered != _step) Enter(c);
        var s = _steps[_step]; _wantCard = false; var point = s.Point(c);
        Commands.HoldStrip = s.Id == "select" || _wantCard; // v0.1.1 (A3 note 6): the cards stay up while the step points at them; v011b note 9: the Engineers' card too
        if (ChosenSquad(c) is >= 0 and var picked) _squad = picked; // "the lit squad" is the one the player picked last
        // The player has begun: a click anywhere, on a panel too. From now on the view is his (v011b note 24).
        if (input.LeftPressed || input.RightPressed || Ui.Clicks != _clicks) _acted = true;
        // v011b notes 15 and 26: a step already done when it began offers Next instead of passing unseen. One done while it is on stays until it has been on leastSeconds, saying so.
        // Review (note 38): an order given while one man was in hand (last frame: the order comes after this part) is the "men" step's deed; a squad's order before the click isn't.
        var orders = c.Deeds.Times("order move") + c.Deeds.Times("order attack"); if (orders > _orders && (_manWas || c.ChosenMan >= 0)) _alone = true; _orders = orders; _manWas = c.ChosenMan >= 0;
        if (!s.Next && !_doneAtStart && (_doneAt >= 0 || s.Done(c))) { if (_doneAt < 0) _doneAt = _now; if (_now - _enteredAt >= InterfaceData.Now.Tutorial.LeastSeconds) Advance(); return; }
        // A wrong click does no harm: before the soldiers are told to move, the right button gives no order. Either way the step says again what to do.
        var wrong = input.LeftPressed && !input.OverPanel || input.RightPressed && !input.OverPanel; if (wrong && _now - _enteredAt > 0.4f) { _wrong++; _againAt = _now; }
        if (_step < _move && input.RightPressed && !input.OverPanel) input.RightPressed = false;
        if (c.Live is null) return;
        // v011b note 24: the view went to what the step is about when it began. Something else on the land it points at later, off the window: the view goes there only while the player
        // hasn't begun, never under his hands. A step that took in several things together has already framed them.
        if (s.Show is null && !_acted && point.StartsWith("land:", StringComparison.Ordinal) && point != _wentFor && Land(c, point[5..]) is { } m && !OnWindow(c, m.At, m.Radius)) { _wentFor = point; Show(c, [point[5..]]); }
        // v011b note 31: the squad being ordered stays on the window while it moves (a glide at most every two seconds).
        // Review: only while it really moves (2 m or more since it was last looked at), so a player who looks elsewhere on purpose isn't pulled back to a squad standing still.
        if (s.Keep && _now - _keptAt > 2 && Land(c, "squad") is { } k) { _keptAt = _now; var moving = Vector2.DistanceSquared(k.At, _keptFrom) > 4; _keptFrom = k.At; if (moving && !OnWindow(c, k.At, k.Radius)) Show(c, OnlySquad); }
    }
    private static readonly string[] OnlySquad = ["squad"];
    private string _wentFor = ""; private bool _doneAtStart; private readonly int _move;
    private Vector2 _size = new(1700, 950);
    /// <summary>A place on the land, with so many metres round it, lies well inside the window and under no panel (the tutorial's box is one).</summary>
    private bool OnWindow(PlayContext c, Vector2 at, float radius = 4)
    {
        if (_project is not { } p || !p(at, 2, out var q)) return false; var r = Math.Clamp(radius / MathF.Max(1, c.Camera.ViewWidthMetres) * _size.X, 4, _size.Y * 0.4f);
        return q.X - r > 40 && q.Y - r > 40 && q.X + r < _size.X - 40 && q.Y + r < _size.Y - 40 && Clear(new Vector4(q - new Vector2(r), q.X + r, q.Y + r), true);
    }
    private Ui.Projection? _project; private Ui? _ui;
    /// <summary>The panels drawn last frame (Ui.Panels): kept and cleared, not made each frame.</summary>
    private readonly List<Vector4> _panels = [];

    private void Enter(PlayContext c)
    {
        _entered = _step; _enteredAt = _now; _wentFor = ""; _wrong = 0; _againAt = -9; _doneAt = -1; _keptAt = _now; _acted = false; _clicks = Ui.Clicks; _zoneAt = new(float.NaN); _side = 0; _alone = false; _manWas = c.ChosenMan >= 0;
        _orders = c.Deeds.Times("order move") + c.Deeds.Times("order attack"); _keptFrom = Land(c, "squad")?.At ?? new Vector2(float.NaN);
        _focus = c.Camera.Focus; _yaw = c.Camera.YawDeg; _width = c.Camera.ViewWidthMetres; _sentFrom.Clear(); _was.Clear(); foreach (var d in Watched) _was[d] = c.Deeds.Times(d);
        if (c.Sight is { } s) foreach (ref readonly var g in s.Groups) if (g.Side == Side.Humans) _sentFrom[g.Number] = new Vector2(g.ToX, g.ToZ);
        var step = _steps[_step]; c.Deeds.Did("tutorial " + step.Id); GameLog.Say(Area.Game, $"Tutorial: step {_step + 1} of {_steps.Count}, {step.Id}");
        if (step.Id == "hold fire" && _holding) { _holding = false; Hold(c, false); }
        // v011b note 24: the view goes to what the step is about before it asks for anything.
        if (c.Live is not null)
        {
            if (step.Home && Land(c, "ship") is { } home) c.Go(Below(c, home.At, Math.Clamp(c.Camera.ViewWidthMetres, 120, 260)), Math.Clamp(c.Camera.ViewWidthMetres, 120, 260));
            else if (step.Zone) Zone(c);
            else if (step.Show is { } show && !AllOnWindow(c, show)) Show(c, show); // already in view (the squad from the step before): the view stays
            else if (step.Point(c) is var point && point.StartsWith("land:", StringComparison.Ordinal) && Land(c, point[5..]) is { } m && !OnWindow(c, m.At, m.Radius)) { _wentFor = point; Show(c, [point[5..]]); }
        }
        _doneAtStart = !step.Next && step.Done(c);
    }
    /// <summary>The view takes in these things on the land together (those that stand), with a little room round them, below the tutorial's box (v011b note 8).</summary>
    private static void Show(PlayContext c, string[] things)
    {
        Vector2 lo = new(float.MaxValue), hi = new(float.MinValue); var n = 0; var men = true; foreach (var t in things) if (Land(c, t) is { } m) { lo = Vector2.Min(lo, m.At - new Vector2(m.Radius)); hi = Vector2.Max(hi, m.At + new Vector2(m.Radius)); n++; men &= t is "squad" or "engineers"; }
        if (n == 0) return; var look = InterfaceData.Now.Tutorial; var width = Math.Clamp(MathF.Max(hi.X - lo.X, hi.Y - lo.Y) * look.Room, men ? look.SquadWidth : 120, 900); c.Go(Below(c, (lo + hi) / 2, width), width);
    }
    private bool AllOnWindow(PlayContext c, string[] things) { foreach (var t in things) if (Land(c, t) is { } m && !OnWindow(c, m.At, m.Radius)) return false; return true; }
    /// <summary>Where the view's middle goes so that this place stands a little below the middle of the window, clear of the box at the top (interface.json tutorial.lower).</summary>
    private static Vector2 Below(PlayContext c, Vector2 at, float width)
    {
        var f = new Vector2(c.Camera.Forward.X, c.Camera.Forward.Z); return f.LengthSquared() > 1e-6f ? at + Vector2.Normalize(f) * width * InterfaceData.Now.Tutorial.Lower : at;
    }
    /// <summary>v011b note 14: the view goes to the edge of the build zone, across the window from the ship, and the edge is drawn there while the step is on.</summary>
    private void Zone(PlayContext c)
    {
        if (c.War is not { } w || Land(c, "ship") is not { } home) return; var f = new Vector2(c.Camera.Forward.X, c.Camera.Forward.Z); var side = f.LengthSquared() > 1e-6f ? Vector2.Normalize(new Vector2(f.Y, -f.X)) : Vector2.UnitX;
        for (var d = 0f; d < 2000; d += 6) { var p = home.At + side * d; if (w.EdgeDepth(p.X, p.Y) < 0) { _zoneAt = p; var width = Math.Clamp(d * 1.6f, 160, InfluenceLine.Side * InfluenceLine.Cell); c.Go(Below(c, home.At + side * MathF.Max(0, d - width * 0.3f), width), width); return; } }
    }
    /// <summary>The next step. v0.1.1 (A3 note 22): whenever a step ends, time goes back to 1x (PlayApp also makes a pause come back to 1x); v011b note 15: the next step says so.</summary>
    private void Advance() { _slowed = _c.Speed > 1; _step++; _c.SlowDown = true; if (_step >= _steps.Count) { _step = -1; Commands.HoldStrip = false; _c.Deeds.Did("tutorial done"); } }
    /// <summary>Skip this step, or all of them.</summary>
    public void Skip(bool all) { if (all) { _step = -1; Commands.HoldStrip = false; if (_holding) { _holding = false; Hold(_c, false); } _c.Deeds.Did("tutorial skipped"); } else Advance(); }
    /// <summary>From the beginning, in the war that runs.</summary>
    public void Restart() { _step = 0; _entered = -2; _holding = true; _told.Clear(); }
    /// <summary>The first human squad in hand, or -1.</summary>
    private static int ChosenSquad(PlayContext c) { if (c.Sight is not { } s) return -1; foreach (ref readonly var g in s.Groups) if (g.Kind == GroupKind.Squad && g.Side == Side.Humans && g.Able > 0 && c.Chosen.Contains(g.Number)) return g.Number; return -1; }

    /// <summary>Our squads hold fire, or shoot at will again: the same order the player has on a key.</summary>
    /// <summary>Each squad is told once (a new squad when it comes); also when the rules don't say whether a squad holds fire.</summary>
    private void Hold(PlayContext c, bool hold)
    {
        if (c.Sight is not { } s) return; if (!hold) _told.Clear(); foreach (ref readonly var g in s.Groups) if (g.Side == Side.Humans && g.Kind == GroupKind.Squad && g.Able > 0 && (hold ? _told.Add(g.Number) || !g.HoldsFire && _askedAgain : true)) c.Battle.Give(new Order(OrderKind.HoldFire, g.Number, What: hold ? 1 : 0));
        _askedAgain = false;
    }
    private readonly HashSet<int> _told = []; private bool _askedAgain = true;

    public void OnTick(PlayContext c) { if (_holding && c.Battle.Tick % 20 == 0) Hold(c, true); }

    // ---- Drawing: the box of words, what is lit and the arrow, the rest dimmed

    public void Draw(PlayContext c, IUi paper)
    {
        if (_step < 0 || _step >= _steps.Count || c.War is null || paper is not Ui ui || c.MapOpen) return; _project = ui.Project; _ui = ui; _size = ui.Size; var s = _steps[_step];
        _panels.Clear(); ui.Panels(_panels); _wantCard = false; var point = s.Point(c); var dt = Math.Clamp(_now - _drawnAt, 0, 0.25f); _drawnAt = _now;
        // v011b note 14: the build zone's edge, drawn on the ground while the step about it is on.
        if (s.Zone && c.War is { } war && float.IsFinite(_zoneAt.X)) { _depth ??= war.EdgeDepth; var edge = InterfaceData.Now.Influence; _zone.Frame(dt, true, _zoneAt, _depth, war.InfluenceVersion, edge); _zone.Draw(ui, edge); }
        // v0.1.1 (A3.4): top middle, just under the resource bar, a little narrower. v011b note 8: to the side where it would lie over what is lit.
        var look = InterfaceData.Now.Tutorial; var wide = MathF.Min(look.Width, ui.Size.X * 0.3f); var top = MathF.Max(look.Top, UiStyle.TopBar + 2); var high = ui.Where("panel tutorial", out var was) ? was.Size.Y : 160; _box = ui.Where("panel tutorial", out _) ? new Vector4(was.At, was.At.X + was.Size.X, was.At.Y + was.Size.Y) : new(float.NaN);
        var at = new Vector2((ui.Size.X - wide) / 2, top);
        Vector2 left = new(16, top), right = new(ui.Size.X - wide - 16, top);
        if (_side == 0 && float.IsFinite(_avoid.X) && Over(at, wide, high) > 0) _side = Over(left, wide, high) <= Over(right, wide, high) ? -1 : 1; if (_side != 0) at = _side < 0 ? left : right;
        ui.Friendly = true; try
        {
            if (ui.Panel("tutorial", "", at, new Vector2(wide, 0), false))
            {
                if (!Fill(ui, s, point, wide - 2 * UiStyle.Pad, _measure ??= text => Wide(_ui!, text))) { ui.EndPanel(); return; }
            }
            ui.EndPanel();
        }
        finally { ui.Friendly = false; }
        if (_step < 0 || _step >= _steps.Count) return;
        _holes.Clear(); if (ui.Where("panel tutorial", out var box)) _holes.Add(new Vector4(box.At, box.At.X + box.Size.X, box.At.Y + box.Size.Y));
        // v011b notes 22 and 31: what the step is about stays lit (no arrow) while the step points elsewhere; lit places on the land are what the box keeps clear of next frame.
        _avoid = new(float.NaN); var also = s.Also is { } a && !(point.Length == a.Length + 5 && point.EndsWith(a, StringComparison.Ordinal)) && Lit(c, ui, a, out var lit) ? lit : (Vector4?)null; if (also is { } l) { _holes.Add(l); _avoid = l; }
        _pointed = Target(c, ui, point, out var hole); if (_pointed) { _holes.Add(hole); if (point.StartsWith("land:", StringComparison.Ordinal)) _avoid = float.IsNaN(_avoid.X) ? hole : new(MathF.Min(_avoid.X, hole.X), MathF.Min(_avoid.Y, hole.Y), MathF.Max(_avoid.Z, hole.Z), MathF.Max(_avoid.W, hole.W)); }
        if (!_pointed && also is null) return; var pulse = 0.6f + 0.4f * MathF.Sin(_now * 5);
        ui.Above(() =>
        {
            Dim(ui); var lit = Light with { W = pulse };
            for (var i = 1; i < _holes.Count; i++) { var h = _holes[i]; ui.Line2(new(h.X, h.Y), new(h.Z, h.Y), lit, 3); ui.Line2(new(h.Z, h.Y), new(h.Z, h.W), lit, 3); ui.Line2(new(h.Z, h.W), new(h.X, h.W), lit, 3); ui.Line2(new(h.X, h.W), new(h.X, h.Y), lit, 3); }
            if (_pointed && box.Size.X > 0)
            {
                // From the box's bottom edge to what is lit, or from its side when that lies higher up.
                var to = _pointAt; var b1 = box.At + box.Size; var from = to.Y > b1.Y ? new Vector2(Math.Clamp(to.X, box.At.X + 20, b1.X - 20), b1.Y) : new Vector2(to.X < box.At.X ? box.At.X : b1.X, box.At.Y + MathF.Min(30, box.Size.Y / 2));
                var d = to - from; var len = d.Length(); if (len > 60) { var u = d / len; to -= u * 14; ui.Line2(from, to, Light, 4); var side = new Vector2(-u.Y, u.X); ui.Line2(to, to - u * 16 + side * 9, Light, 4); ui.Line2(to, to - u * 16 - side * 9, Light, 4); }
            }
        });
    }
    /// <summary>The box's words and buttons, on any window. v011b note 36: the buttons come right after the step's words, so a line said below them (done, speed, where, again) never
    /// moves them under the mouse. Note 1: each button as wide as its words; one that doesn't fit beside the others in the room goes on a line of its own. False: the tutorial ended.</summary>
    private bool Fill(IUi ui, Step s, string point, float room, Func<string, float> wide)
    {
        ui.Text($"Step {_step + 1} of {_steps.Count}", Ui.Dim, 14); ui.Text(s.Words, Paper, 19);
        ui.Space(6); var used = 0f;
        if (s.Next || _doneAtStart) { var next = _step == _steps.Count - 1 ? "Done" : "Next"; used = wide(next); ui.Call("tutorial.next"); if (ui.Button(next, used)) Advance(); }
        var skip = wide("Skip step"); if (used > 0) { if (used + 7 + skip <= room) ui.SameLine(); else used = 0; } ui.Call("tutorial.skip"); if (ui.Button("Skip step", skip)) Skip(false); used += (used > 0 ? 7 : 0) + skip;
        var end = wide("End tutorial"); if (used + 7 + end <= room) ui.SameLine(); ui.Call("tutorial.end"); if (ui.Button("End tutorial", end)) Skip(true);
        if (_step < 0 || _step >= _steps.Count) return false;
        if (_doneAt >= 0) ui.Text("Done.", Light, 17);
        if (_slowed) ui.Text("Speed back to 1x.", Light, 16);
        // Note 32: no arrow to what can't be seen whole: the place is named instead.
        if (!_pointed && Place(point) is { Length: > 0 } where) ui.Text(where, Light, 16);
        if (_wrong > 0 && _now - _againAt < 6) ui.Text(s.Again, Light, 17);
        return true;
    }
    /// <summary>A button's width: its words in the box's letters, with room.</summary>
    private static float Wide(Ui ui, string text) => MathF.Ceiling(ui.Measure(text, UiStyle.TextBody)) + 24;
    /// <summary>How much of the lit places of last frame a box placed here would cover (square points).</summary>
    private float Over(Vector2 at, float wide, float high)
    {
        var w = MathF.Min(at.X + wide, _avoid.Z) - MathF.Max(at.X, _avoid.X); var h = MathF.Min(at.Y + high, _avoid.W) - MathF.Max(at.Y, _avoid.Y); return w > 0 && h > 0 ? w * h : 0;
    }

    /// <summary>v0.1.1 (A3 note 32): where a named thing is, in words, for when no arrow can be drawn to it. "" for things on the land (the view goes there).</summary>
    private static string Place(string point)
    {
        bool Is(string family) => point.StartsWith(family, StringComparison.Ordinal); // families with their dot, so that no bare family name reads as a pointer
        return Is("squads.") ? "At the bottom of the screen." : Is("order.") || Is("formation.") ? "In the panel at the bottom right." : Is("build.") ? "In the build menu." : Is("make.") ? "In the ship's panel."
            : Is("recipe.") ? "In the works' panel." : Is("time.") || Is("strip.") ? "At the top of the screen." : Is("map.") ? "On the small map, bottom left." : Is("panel.") ? "On the right, above the panel." : "";
    }

    /// <summary>The rectangle (x0, y0, x1, y1) lies whole on the window and no panel lies over it. A named thing may lie inside its own panel; a thing on the land under no panel at all.</summary>
    private bool Clear(Vector4 r, bool land, bool box = true)
    {
        if (r.X < 0 || r.Y < 0 || r.Z > _size.X || r.W > _size.Y) return false;
        foreach (var p in _panels)
        {
            if (!box && p == _box) continue; // v011b note 8: the box moves aside from what is lit, so what is lit doesn't go dark under it
            if (p.X >= r.Z || p.Z <= r.X || p.Y >= r.W || p.W <= r.Y) continue; // apart
            if (land || !(p.X <= r.X && p.Y <= r.Y && p.Z >= r.Z && p.W >= r.W)) return false;
        }
        return true;
    }

    /// <summary>Where on the window the step points: a named thing, or something on the land; false when it can't be seen whole (note 32).</summary>
    private bool Target(PlayContext c, Ui ui, string point, out Vector4 hole)
    {
        hole = default; if (point == "") return false;
        if (!point.StartsWith("land:", StringComparison.Ordinal)) { if (!ui.Where(point, out var p) || !Clear(new Vector4(p.At, p.At.X + p.Size.X, p.At.Y + p.Size.Y), false)) return false; hole = new Vector4(p.At - new Vector2(6), p.At.X + p.Size.X + 6, p.At.Y + p.Size.Y + 6); _pointAt = p.At + p.Size / 2; return true; }
        if (!Lit(c, ui, point[5..], out hole)) return false; _pointAt = new Vector2(hole.X + hole.Z, hole.Y + hole.W) / 2; return true;
    }
    /// <summary>The square on the window round a thing on the land, as big as it is (at least 24 points); false when its middle is off the window or under a panel.</summary>
    private bool Lit(PlayContext c, Ui ui, string what, out Vector4 hole)
    {
        hole = default; if (Land(c, what) is not { } m || ui.Project is not { } project || !project(m.At, 2, out var q) || !Clear(new Vector4(q - new Vector2(4), q.X + 4, q.Y + 4), true, box: false)) return false;
        var r = Math.Clamp(m.Radius / MathF.Max(1, c.Camera.ViewWidthMetres) * ui.Size.X, 24, ui.Size.Y * 0.4f); hole = new Vector4(q - new Vector2(r), q.X + r, q.Y + r); return true;
    }

    /// <summary>What on the land: a squad (the one in hand, else the one the player picked, else the nearest the ship) or our Engineers (the ring their size, note 30), the ship,
    /// the starter base together ("base", v011b note 8), a building, the iron or coal nearest the ship.</summary>
    private static (Vector2 At, float Radius)? Land(PlayContext c, string what)
    {
        if (c.Sight is not { } s || c.War is not { } war) return null; war.Building(war.War.Ours, out var ship); var home = new Vector2(ship.X, ship.Z);
        switch (what)
        {
            case "ship": return (home, 40);
            case "base":
                {
                    Vector2 lo = new(float.MaxValue), hi = new(float.MinValue); var n = 0; foreach (var t in Base) if (Land(c, t) is { } m) { lo = Vector2.Min(lo, m.At - new Vector2(m.Radius)); hi = Vector2.Max(hi, m.At + new Vector2(m.Radius)); n++; }
                    return n == 0 ? null : ((lo + hi) / 2, MathF.Max(hi.X - lo.X, hi.Y - lo.Y) / 2);
                }
            case "squad" or "engineers":
                {
                    var kind = what == "squad" ? GroupKind.Squad : GroupKind.Engineers; var group = -1; var at = Vector2.Zero; var least = float.MaxValue; var picked = what == "squad" ? ChosenSquad(c) is >= 0 and var p ? p : Of(c)?._squad ?? -1 : -1;
                    foreach (ref readonly var g in s.Groups) if (g.Side == Side.Humans && g.Kind == kind && g.Able > 0 && (g.Number == picked ? -1 : Vector2.Distance(new(g.X, g.Z), home)) is var d && d < least) { least = d; group = g.Number; at = new(g.X, g.Z); }
                    if (group < 0) return null; var most = 6f; foreach (ref readonly var man in c.Battle.Bodies) if (man.Side == Side.Humans && man.Act != Act.Dead && c.Battle.GroupOf(man.Id) == group) most = MathF.Max(most, Vector2.Distance(new((float)man.X, (float)man.Z), at) + 2);
                    return (at, MathF.Min(most, 60));
                }
            case "iron" or "coal":
                {
                    var good = what == "iron" ? Good.Iron : Good.Coal; Span<PatchNow> p = stackalloc PatchNow[256]; var n = war.CopyPatches(p); (Vector2, float)? best = null; var least = float.MaxValue; for (var i = 0; i < n; i++) if (p[i].Good == good && p[i].Found && p[i].Left > 0 && Vector2.Distance(new(p[i].X, p[i].Z), home) is var d && d < least) { least = d; best = (new(p[i].X, p[i].Z), MathF.Max(15, p[i].Radius)); }
                    return best;
                }
            default: return Ours(c, what) is { } b ? (new Vector2(b.X, b.Z), 20) : null;
        }
    }

    /// <summary>Everything but the holes goes darker: columns between the holes' edges, and in each the parts no hole covers.</summary>
    private void Dim(Ui ui)
    {
        Span<float> xs = stackalloc float[2 + 2 * 4]; var n = 0; xs[n++] = 0; xs[n++] = ui.Size.X; foreach (var h in _holes) { if (n + 2 > xs.Length) break; xs[n++] = Math.Clamp(h.X, 0, ui.Size.X); xs[n++] = Math.Clamp(h.Z, 0, ui.Size.X); } xs[..n].Sort();
        Span<Vector2> cut = stackalloc Vector2[4];
        for (var i = 0; i + 1 < n; i++)
        {
            float a = xs[i], b = xs[i + 1]; if (b - a < 0.5f) continue; var m = 0; foreach (var h in _holes) if (h.X <= a && h.Z >= b && m < cut.Length) cut[m++] = new Vector2(h.Y, h.W); cut[..m].Sort((p, q) => p.X.CompareTo(q.X));
            var y = 0f; for (var k = 0; k < m; k++) { if (cut[k].X > y) ui.Box(new Vector2(a, y), new Vector2(b - a, cut[k].X - y), Shade); y = MathF.Max(y, cut[k].Y); } if (y < ui.Size.Y) ui.Box(new Vector2(a, y), new Vector2(b - a, ui.Size.Y - y), Shade);
        }
    }

    public void Dispose() { if (_current == this) { _current = null; Commands.HoldStrip = false; } }
}
