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
    /// <summary>One step. Point: a name on the window ("build.mine"), or "land:" and what on the land ("land:squad"), or "" for nothing. Done: asked each frame. Next: it has a button instead.</summary>
    private sealed record Step(string Id, string Words, string Again, Func<PlayContext, string> Point, Func<PlayContext, bool> Done, bool Next = false);

    private static readonly Vector4 Paper = new(0.93f, 0.90f, 0.80f, 1), Ink = new(0.02f, 0.02f, 0.025f, 1), Light = new(1f, 0.55f, 0.05f, 1), Shade = new(0, 0, 0, 0.55f);
    /// <summary>Where it stands: -1 off or ended. Saved with the war.</summary>
    [Kept] private int _step = -1;
    /// <summary>Our squads hold their fire until the step that explains it. Saved with the war.</summary>
    [Kept] private bool _holding;
    private readonly List<Step> _steps; private readonly PlayContext _c; private float _now, _againAt = -9, _enteredAt; private int _entered = -2, _wrong;
    private Vector3 _focus; private float _yaw, _width; private readonly Dictionary<int, Vector2> _sentFrom = []; private readonly List<Vector4> _holes = []; private Vector2 _pointAt; private bool _pointed;

    public string Name => "Tutorial";
    /// <summary>First, so that a wrong right click is taken before anybody gives an order with it.</summary>
    public int Order => 2;
    /// <summary>The step it is on, by name; "" when it is off.</summary>
    public string Now => _step >= 0 && _step < _steps.Count ? _steps[_step].Id : "";
    public bool On => _step >= 0;
    public int Count => _steps.Count;
    public int At => _step;

    public Tutorial(PlayContext c)
    {
        _c = c; _steps = Steps(c.Map); if (c.War is not null && c.Setup.Tutorial) { _step = 0; _holding = true; }
    }

    // ---- What it teaches, in this order (docs/DEMO.md)

    private static List<Step> Steps(KeyMap keys)
    {
        string K(string deed) => keys[deed];
        return
        [
            new("welcome", "Welcome. This is your ship. It is your headquarters. If it falls, you lose. Click Next.", "Click the Next button in this box.", _ => "land:ship", _ => false, Next: true),
            new("look", "Look around. Move the mouse to the edge of the screen, or press the arrow keys.", "Push the mouse against any edge of the screen. The view slides that way.", _ => "", c => Moved(c) > 25),
            new("turn", "Turn the view. Hold down the middle mouse button (the wheel) and move the mouse.", "Press the wheel down, keep it down, and move the mouse left or right.", _ => "", c => Turned(c) > 15),
            new("zoom", "Roll the mouse wheel. One way brings you closer, the other takes you further out.", "Roll the wheel a few clicks, either way.", _ => "", c => Zoomed(c)),
            new("select", "These are your soldiers. Click one of them with the left mouse button.", "Click right on a soldier. You can also hold the left button and drag a box round them.", _ => "land:squad", c => Has(c, GroupKind.Squad)),
            new("move", "They are selected. Now click on the ground with the right mouse button. They walk there.", "Use the right button, on the ground, a little away from them.", _ => "", Sent),
            new("engineers", "These are your Engineers. They build everything. You put down an outline; they walk there and build it. Nothing rises without them. Click them.", "Click one of the Engineers. Their label says Engineers.", _ => "land:engineers", c => Has(c, GroupKind.Engineers)),
            new("bar", $"Press Build at the bottom right, or the {K("build")} key.", "The button that says Build is at the bottom right of the screen.", _ => "build", Bar),
            new("mine", "Click Mine.", "The bar is open at the bottom. Click the button that says Mine.", c => Bar(c) ? "build.mine" : "build", c => Planning(c, "mine") || Stands(c, "mine")),
            new("place mine", "A mine digs the ore under it. Ore shows as coloured rocks on the ground, each ore its own colour. Click on the lit iron. Green means it can stand there.", "Move the mouse over the lit place. Where the outline is green, click. Red says why not.", c => Planning(c, "mine") ? "land:iron" : Bar(c) ? "build.mine" : "build", c => Stands(c, "mine")),
            new("works", "Now an ammunition works. Press Build, click Ammunition works, and put it on open ground near the ship.", "Build, then Ammunition works, then a click where the outline is green.", c => Planning(c, "ammo_works") ? "" : Bar(c) ? "build.ammo_works" : "build", c => Stands(c, "ammo_works")),
            new("coal", "Ammunition is made from iron and coal. You need a mine on coal too. Press Build, click Mine, and click on the lit coal.", "Build, then Mine, then a click on the lit coal, where the outline is green.", c => Planning(c, "mine") ? "land:coal" : Bar(c) ? "build.mine" : "build", c => MineOn(c, Good.Coal)),
            new("farm", "New people cost food. Build a farm: Build, Farm, then a click on open ground near the ship. Workers from the ship work the mines, the farm and the works.", "Build, then Farm, then a click where the outline is green.", c => Planning(c, "farm") ? "" : Bar(c) ? "build.farm" : "build", c => Stands(c, "farm")),
            new("wait", "The Engineers walk there and build, one outline after another. When nothing is left to build, they mend. Make time go faster: click 16x at the top. It slows down by itself when something happens.", "Wait until all four are built. 16x at the top makes it quicker.", _ => "time.16x", c => Finished(c, "ammo_works") && Finished(c, "farm") && MineOn(c, Good.Iron, true) && MineOn(c, Good.Coal, true)),
            new("recipe", "Click your ammunition works. Then click Rounds. Rounds are ammunition for rifles.", "First click the ammunition works on the ground. Its panel opens. Then click Rounds.", c => Chosen(c, "ammo_works") ? "recipe.rounds" : "land:ammo_works", c => Makes(c, "ammo_works", "Rounds")),
            new("ship", "Now order new people. Click your ship.", "Click on the big ship.", _ => "land:ship", c => c.War is { } w && c.ChosenBuilding == w.War.Ours),
            new("squad", "Click Rifle squad. It costs food. Several orders can wait in line. Squads are never topped up: wounded men come back from the hospital.", "In the ship's panel, click the button that says Rifle squad.", c => c.War is { } w && c.ChosenBuilding == w.War.Ours ? "make.squad" : "land:ship", c => c.Deeds.Times("make squad") > 0 || c.Deeds.Times("press make.squad") > 0),
            new("depot", "Ammunition travels by itself. Build a supply depot near your soldiers: Build, Supply depot, then click.", "Build, then Supply depot, then a click where the outline is green.", c => Planning(c, "depot") ? "" : Bar(c) ? "build.depot" : "build", c => Stands(c, "depot")),
            new("trucks", "Trucks fill the supply depot by themselves. Squads near it take what they need. You never hand it out. The Supply panel shows how it goes.", "Click Next when you have read this.", _ => "panel.supply", _ => false, Next: true),
            new("box", "When a squad runs out, an empty box shows over it. It means no ammunition reaches them. The Supply panel says why: often a mine, the farm or the works is short of something.", "Click Next when you have read this.", _ => "", _ => false, Next: true),
            new("think", "Your soldiers look after themselves. They take cover, help each other, fetch ammunition and shoot.", "Click Next when you have read this.", _ => "", _ => false, Next: true),
            new("green", "Green soldiers shoot early, far and badly. Veterans, and squads with an officer near them, wait until bugs come closer. Then they hit more.", "Click Next when you have read this.", _ => "", _ => false, Next: true),
            new("attack", $"Now the orders. Attack-move: select a squad, press {KeyMap.Shown(K("attack"))} or the Attack button, then hold the left button down on the ground until the red ring is full. They walk there and fight whatever they meet on the way. Until the war has begun, every attack must be held for a second like this, so that nobody starts it by accident.", $"Click a soldier first. Then {KeyMap.Shown(K("attack"))}, then hold the left button down on the ground for a second.", c => Has(c, GroupKind.Squad) ? "order.attack" : "land:squad", c => Since(c, "order attack") > 0),
            new("stop", $"Stop: press {KeyMap.Shown(K("stop"))} or the Stop button. They stop where they are and forget the order.", $"With the squad still selected, press {KeyMap.Shown(K("stop"))}.", c => Has(c, GroupKind.Squad) ? "order.stop" : "land:squad", c => Since(c, "order stop") > 0),
            new("hold", $"Hold: press {K("hold")} or the Hold button. They stay on this spot and fight from it. They will not chase.", $"With the squad selected, press {K("hold")}.", c => Has(c, GroupKind.Squad) ? "order.hold" : "land:squad", c => Since(c, "order hold") > 0),
            new("back", $"Fall back: press {K("back")} or the Fall back button. They go away from the bugs, into a trench line, behind a bank or to a supply depot. Hold Shift with any order: they do it after what they do now. The armed truck takes the same orders.", $"With the squad selected, press {K("back")}.", c => Has(c, GroupKind.Squad) ? "order.back" : "land:squad", c => Since(c, "order back") > 0),
            new("ghosts", "Select a squad. Hold the right button and drag. Each soldier shows a ghost where he will stand. Let go, and they go there.", "Select soldiers first. Then hold the right button down, move the mouse, and let go.", c => Has(c, GroupKind.Squad) ? "" : "land:squad", c => Since(c, "ghosts") > 0),
            new("formations", $"Formations: {K("line")}, {K("loose")}, {K("column")} and {K("ring")}, or the buttons at the bottom left, choose how a squad stands: line, loose, column, ring. Pick one now.", $"With a squad selected, press {K("line")} or click Line at the bottom left.", c => Has(c, GroupKind.Squad) ? "formation.line" : "land:squad", c => Since(c, "formation line") + Since(c, "formation loose") + Since(c, "formation column") + Since(c, "formation ring") > 0),
            new("hold fire", $"Until now your squads held their fire. The tutorial did that. From now on they shoot at any bug in range. The bugs leave you alone until your side shoots at them. Then the whole Hive comes. {K("holdfire")} turns hold fire on and off: press it twice now, on and off again.", $"With a squad selected, press {K("holdfire")} two times.", c => Has(c, GroupKind.Squad) ? "order.holdfire" : "land:squad", c => Since(c, "order holdfire") >= 2),
            new("goal", $"Your goal: find and destroy the Hive. Keep your ship standing. Orbit saw the Hive inside the pulsing red circle on the small map at the bottom left ({K("map")}: the whole map). Send a squad there to find it. Keep collecting resources and building. The tutorial ends here.", "Click Done.", _ => "map.hive", _ => false, Next: true),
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
    /// <summary>How often the player has done this since the step began.</summary>
    private static int Since(PlayContext c, string deed) => Of(c) is { } t ? c.Deeds.Times(deed) - t._was.GetValueOrDefault(deed) : 0;
    private static readonly string[] Watched = ["order attack", "order stop", "order hold", "order back", "order holdfire", "ghosts", "formation line", "formation loose", "formation column", "formation ring"];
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
        _now += input.Dt; _current = this; if (_step < 0 || c.War is null) return; if (_step >= _steps.Count) { _step = -1; return; }
        if (_entered != _step) Enter(c);
        var s = _steps[_step]; if (!s.Next && s.Done(c)) { Advance(); return; }
        // A wrong click does no harm: before the soldiers are told to move, the right button gives no order. Either way the step says again what to do.
        var wrong = input.LeftPressed && !input.OverPanel || input.RightPressed && !input.OverPanel; if (wrong && _now - _enteredAt > 0.4f) { _wrong++; _againAt = _now; }
        if (_step < 5 && input.RightPressed && !input.OverPanel) input.RightPressed = false;
        // Something on the land that isn't on the window: the view goes there, once for each thing.
        var point = s.Point(c); if (point.StartsWith("land:", StringComparison.Ordinal) && point != _wentFor && c.Live is not null && Land(c, point[5..]) is { } m) { _wentFor = point; if (!OnWindow(c, m.At)) c.Go(m.At, Math.Clamp(c.Camera.ViewWidthMetres, 120, 260)); }
    }
    private string _wentFor = "";
    private Vector2 _size = new(1700, 950);
    private bool OnWindow(PlayContext c, Vector2 at) => _project is { } p && p(at, 2, out var q) && q.X > 60 && q.Y > 60 && q.X < _size.X - 60 && q.Y < _size.Y - 60;
    private Ui.Projection? _project;

    private void Enter(PlayContext c)
    {
        _entered = _step; _enteredAt = _now; _wentFor = ""; _wrong = 0; _againAt = -9; _focus = c.Camera.Focus; _yaw = c.Camera.YawDeg; _width = c.Camera.ViewWidthMetres; _sentFrom.Clear(); _was.Clear(); foreach (var d in Watched) _was[d] = c.Deeds.Times(d);
        if (c.Sight is { } s) foreach (ref readonly var g in s.Groups) if (g.Side == Side.Humans) _sentFrom[g.Number] = new Vector2(g.ToX, g.ToZ);
        c.Deeds.Did("tutorial " + _steps[_step].Id); GameLog.Say(Area.Game, $"Tutorial: step {_step + 1} of {_steps.Count}, {_steps[_step].Id}");
        if (_steps[_step].Id == "hold fire" && _holding) { _holding = false; Hold(c, false); }
    }
    private void Advance() { _step++; if (_step >= _steps.Count) { _step = -1; _c.Deeds.Did("tutorial done"); } }
    /// <summary>Skip this step, or all of them.</summary>
    public void Skip(bool all) { if (all) { _step = -1; if (_holding) { _holding = false; Hold(_c, false); } _c.Deeds.Did("tutorial skipped"); } else Advance(); }
    /// <summary>From the beginning, in the war that runs.</summary>
    public void Restart() { _step = 0; _entered = -2; _holding = true; _told.Clear(); }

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
        if (_step < 0 || _step >= _steps.Count || c.War is null || paper is not Ui ui || c.MapOpen) return; _project = ui.Project; _size = ui.Size; var s = _steps[_step]; var wide = MathF.Min(460, ui.Size.X * 0.32f); var at = new Vector2(12, 64);
        ui.Friendly = true; try
        {
            if (ui.Panel("tutorial", "", at, new Vector2(wide, 0), false))
            {
                ui.Text($"Step {_step + 1} of {_steps.Count}", Ui.Dim, 14); ui.Text(s.Words, Paper, 19);
                if (_wrong > 0 && _now - _againAt < 6) ui.Text(s.Again, Light, 17);
                ui.Space(6); if (s.Next) { ui.Call("tutorial.next"); if (ui.Button(_step == _steps.Count - 1 ? "Done" : "Next", 110)) Advance(); ui.SameLine(); }
                ui.Call("tutorial.skip"); if (ui.Button("Skip this step", 150)) Skip(false); ui.SameLine(); ui.Call("tutorial.end"); if (ui.Button("End the tutorial", 170)) Skip(true);
            }
            ui.EndPanel();
        }
        finally { ui.Friendly = false; }
        _holes.Clear(); if (ui.Where("panel tutorial", out var box)) _holes.Add(new Vector4(box.At, box.At.X + box.Size.X, box.At.Y + box.Size.Y));
        _pointed = Target(c, ui, s.Point(c), out var hole); if (_pointed) _holes.Add(hole);
        if (!_pointed) return; var pulse = 0.6f + 0.4f * MathF.Sin(_now * 5);
        ui.Above(() =>
        {
            Dim(ui); var h = _holes[^1]; var lit = Light with { W = pulse };
            ui.Line2(new(h.X, h.Y), new(h.Z, h.Y), lit, 3); ui.Line2(new(h.Z, h.Y), new(h.Z, h.W), lit, 3); ui.Line2(new(h.Z, h.W), new(h.X, h.W), lit, 3); ui.Line2(new(h.X, h.W), new(h.X, h.Y), lit, 3);
            if (box.Size.X > 0) { var from = new Vector2(box.At.X + box.Size.X, box.At.Y + 30); var to = _pointAt; var d = to - from; var len = d.Length(); if (len > 60) { var u = d / len; to -= u * 14; ui.Line2(from, to, Light, 4); var side = new Vector2(-u.Y, u.X); ui.Line2(to, to - u * 16 + side * 9, Light, 4); ui.Line2(to, to - u * 16 - side * 9, Light, 4); } }
        });
    }

    /// <summary>Where on the window the step points: a named thing, or something on the land.</summary>
    private bool Target(PlayContext c, Ui ui, string point, out Vector4 hole)
    {
        hole = default; if (point == "") return false;
        if (!point.StartsWith("land:", StringComparison.Ordinal)) { if (!ui.Where(point, out var p)) return false; hole = new Vector4(p.At - new Vector2(6), p.At.X + p.Size.X + 6, p.At.Y + p.Size.Y + 6); _pointAt = p.At + p.Size / 2; return true; }
        if (Land(c, point[5..]) is not { } m || ui.Project is not { } project || !project(m.At, 2, out var q) || q.X < 0 || q.Y < 0 || q.X > ui.Size.X || q.Y > ui.Size.Y) return false;
        var r = Math.Clamp(m.Radius / MathF.Max(1, c.Camera.ViewWidthMetres) * ui.Size.X, 40, 220); hole = new Vector4(q - new Vector2(r), q.X + r, q.Y + r); _pointAt = q; return true;
    }

    /// <summary>What on the land: our first squad, our Engineers, the ship, a building, the iron or coal nearest the ship.</summary>
    private static (Vector2 At, float Radius)? Land(PlayContext c, string what)
    {
        if (c.Sight is not { } s || c.War is not { } war) return null; war.Building(war.War.Ours, out var ship); var home = new Vector2(ship.X, ship.Z);
        switch (what)
        {
            case "ship": return (home, 40);
            case "squad" or "engineers":
                { var kind = what == "squad" ? GroupKind.Squad : GroupKind.Engineers; (Vector2, float)? best = null; var least = float.MaxValue; foreach (ref readonly var g in s.Groups) if (g.Side == Side.Humans && g.Kind == kind && g.Able > 0 && Vector2.Distance(new(g.X, g.Z), home) is var d && d < least) { least = d; best = (new(g.X, g.Z), 12); } return best; }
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

    public void Dispose() { if (_current == this) _current = null; }
}
