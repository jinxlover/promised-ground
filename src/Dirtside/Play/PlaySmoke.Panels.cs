using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// --play-smoke FOLDER --only panels: the tutorial from its first step to its last on the standard planet, by the player's hands; then every panel's buttons once,
// fast time at 64x until a fight stops it, and a setting of the New war page that reaches the war and survives a save.
public sealed partial class PlaySmoke
{
    private Tutorial Tut => _app.Parts.OfType<Tutorial>().First();
    private IWar W => C.War!;

    /// <summary>Clicks the thing with this name (ui.Call), wherever it was drawn.</summary>
    private void ClickName(string name, int wait = 3) { Mouse(() => { var ok = _app.Ui.Where(name, out var p); Check(ok, $"\"{name}\" is not on the window"); return ok ? p.At + p.Size / 2 : new Vector2(5); }, wait); Button(0); }
    private void Step(string id, int most = 1200) => Until(most, () => Tut.Now != id, $"the tutorial stayed at \"{id}\"");
    private int KindNo(string name) { foreach (var k in W.BuildingKinds) if (k.Name == name) return k.Number; return -1; }
    private BuildingNow Ship() { W.Building(W.War.Ours, out var s); return s; }
    private BuildingNow? Mine(string kind) { var all = new BuildingNow[1300]; var n = W.CopyBuildings(all); var k = KindNo(kind); for (var i = 0; i < n; i++) if (all[i].Side == Side.Humans && all[i].Kind == k && !all[i].Ruin) return all[i]; return null; }
    /// <summary>A place where the rules say this building may stand, searched outwards from a point.</summary>
    private Vector2 Spot(string kind, Vector2 from)
    {
        var k = KindNo(kind); for (var r = 0f; r < 400; r += 6) for (var a = 0f; a < MathF.Tau; a += r < 1 ? 9 : 6 / MathF.Max(6, r))
            { var p = from + r * new Vector2(MathF.Cos(a), MathF.Sin(a)); var g = W.CanBuild(new Order(OrderKind.Build, -1, p.X, p.Y, p.X, p.Y + 10, k)); if (g.Can && g.CanPay) return p; }
        var why = W.CanBuild(new Order(OrderKind.Build, -1, from.X, from.Y, from.X, from.Y + 10, k)); Check(false, $"nowhere for a {kind}: {why.Why}"); return from;
    }
    /// <summary>The nearest found field of this ore to the ship.</summary>
    private Vector2 Field(Good good) { var s = Ship(); var best = new Vector2(s.X, s.Z); var least = float.MaxValue; var p = new PatchNow[256]; var n = W.CopyPatches(p); for (var i = 0; i < n; i++) if (p[i].Good == good && p[i].Found && Vector2.Distance(new(p[i].X, p[i].Z), new(s.X, s.Z)) is var d && d < least) { least = d; best = new(p[i].X, p[i].Z); } return best; }
    /// <summary>Looks there, then puts the building in hand down by a click.</summary>
    private void PutDown(Func<Vector2> at) { var p = Vector2.Zero; Do(2, () => { p = at(); See(p, 160); Console.WriteLine($"  putting it at {p.X:0} {p.Y:0}"); }); Do(40, () => { }); Mouse(() => Seen(p), 4); Button(0); Do(10, () => { }); }
    private GroupInfo? Nearest(GroupKind kind) { var s = Ship(); GroupInfo? best = null; var least = float.MaxValue; foreach (ref readonly var g in C.Sight!.Groups) if (g.Side == Side.Humans && g.Kind == kind && g.Able > 0 && Vector2.Distance(new(g.X, g.Z), new(s.X, s.Z)) is var d && d < least) { least = d; best = g; } return best; }
    /// <summary>Clicks on one of that group's people.</summary>
    private void ClickGroup(GroupKind kind)
    {
        var body = new Vector2(); var group = -1; Do(2, () => { if (Nearest(kind) is not { } g) { Check(false, $"no {kind}"); return; } group = g.Number; body = Body(group); See(body, 70); }); Do(40, () => { });
        Mouse(() => Seen(Body(group), 0.9f), 4); Button(0); Do(10, () => { }); // where he is now: he may be walking
        Vector2 Body(int g) { foreach (ref readonly var b in C.Battle.Bodies) if (b.Act != Act.Dead && C.Battle.GroupOf(b.Id) == g) return new((float)b.X, (float)b.Z); return body; }
    }
    private void ClickBuilding(Func<BuildingNow?> b) { var p = Vector2.Zero; Do(2, () => { if (b() is { } x) { p = new(x.X, x.Z); See(p, 120); } else Check(false, "no such building"); }); Do(40, () => { }); Mouse(() => Seen(p, 1), 4); Button(0); Do(10, () => { }); }

    private void Panels()
    {
        // ---- The tutorial, offered on the first start.
        Do(60, () => { }); Do(1, () => Check(_app.Ui.Find(KeysPage.Arrows) is not null, "the keys weren't asked on the first start")); Picture("first_keys.png", 5); Click(KeysPage.Arrows); Do(20, () => Check(_app.Settings.KeysAsked && !_app.Settings.Wasd, "the answer wasn't kept"));
        Do(1, () => Check(_app.Ui.Find("Play the tutorial") is not null, "the tutorial wasn't offered on the first start")); Picture("first_start.png", 5); Click("Play the tutorial");
        Until(3000, () => _app.Battles == 2 && _app.Context?.War is not null && !_app.Menu.Open, "the tutorial's war never began"); Do(30, () => { Check(Tut.On && Tut.Now == "welcome", $"the tutorial isn't at its start: {Tut.Now}"); Console.WriteLine($"  tutorial letters: {_app.Ui.FriendlyName}"); });
        Picture("tutorial_welcome.png", 20); ClickName("tutorial.next"); Step("welcome", 60);
        Hold("Right", 50); Step("look", 300);
        Mouse(() => _app.Ui.Size * 0.5f); Do(2, () => _app.Hands.Button(2, true)); Mouse(() => _app.Ui.Size * new Vector2(0.62f, 0.5f), 6); Do(2, () => _app.Hands.Button(2, false)); Step("turn", 300);
        Mouse(() => _app.Ui.Size * 0.5f); Do(40, () => _app.Hands.Wheel(-6)); Step("zoom", 300);
        Do(2, () => HoldsFire(false, "a squad holds fire at the tutorial's start (v011b note 6: they shoot from the start)"));
        Picture("tutorial_select.png", 30); ClickGroup(GroupKind.Squad); Step("select", 300);
        // A wrong click first: harmless, and the step says it again.
        Mouse(() => new Vector2(_app.Ui.Size.X * 0.5f, 30)); Button(0); Do(10, () => Check(Tut.Now == "move", "a wrong click changed the step"));
        ClickGroup(GroupKind.Squad); Do(2, () => { }); Mouse(() => Nearest(GroupKind.Squad) is { } g ? Seen(new Vector2(g.X + 25, g.Z + 10)) : new Vector2(5), 4); Button(1); Step("move", 300);
        ClickName("tutorial.next"); Step("kit", 60); // v0.1.1 (item 14): the starter kit stands; it is shown, then the build bar is taught with a hospital
        ClickGroup(GroupKind.Engineers); Step("engineers", 300);
        ClickName("order.build"); Step("bar", 120); ClickName("build.hospital"); Picture("tutorial_hospital.png", 5); PutDown(() => { var s = Ship(); return Spot("hospital", new Vector2(s.X - 70, s.Z - 50)); }); Step("hospital", 300);
        ClickName("tutorial.next"); Step("influence", 60);
        ClickName("time.16x"); Picture("tutorial_wait.png", 20); Step("wait", 14000); Do(2, () => Check(C.Speed <= 1, $"time stayed at {C.Speed}x when the step ended"));
        ClickBuilding(() => Mine("ammo_works")); Picture("tutorial_works.png", 10); ClickName("recipe.rounds"); Step("recipe", 300); ClickName("tutorial.next"); Step("deconstruct", 60);
        Do(2, () => C.Chosen = C.Chosen); ClickBuilding(() => { var s = Ship(); return s with { X = s.X + 6, Z = s.Z + 10 }; }); Step("ship", 300); Picture("tutorial_ship.png", 10);
        // Note 25: while Rifle squad is grey for want of idle workers, the step points at Workers.
        Do(2, () => Check(W.Makes.First(m => m.Name == "squad").Why == "" || _app.Ui.Where("make.worker", out _), "Rifle squad is grey and Workers isn't on the window"));
        for (var k = 0; k < 3; k++) ClickName("make.worker"); Do(2, () => C.Speed = 16); Until(6000, () => W.Makes.First(m => m.Name == "squad").Why == "", "Rifle squad stayed grey"); Do(2, () => C.Speed = 1);
        ClickName("make.squad"); Step("squad", 300);
        // A2 2.7 (v0.1.1): the kit's supply depot, an ammo crate near the lit squad, the chain, the depot read.
        ClickName("tutorial.next"); Step("depot", 60);
        ClickGroup(GroupKind.Engineers); Press("B"); ClickName("build.crate"); PutDown(() => Nearest(GroupKind.Squad) is { } g ? Spot("crate", new Vector2(g.X + 8, g.Z)) : Vector2.Zero); Step("crate", 300);
        ClickName("tutorial.next"); Step("chain", 60);
        ClickBuilding(() => Mine("depot")); Picture("tutorial_read.png", 5); Step("read", 300); Do(2, () => C.ChosenBuilding = -1);
        foreach (var id in (string[])["strip", "box"]) { ClickName("tutorial.next"); Step(id, 60); }
        // The orders are practised: each step waits for its key or button; Next is not offered.
        Do(2, () => Check(_app.Ui.Where("tutorial.next", out _) is false, "the attack step offers Next")); ClickGroup(GroupKind.Squad); Picture("tutorial_orders.png", 5); ClickName("order.attack"); var aim = Vector2.Zero; Do(2, () => { if (Nearest(GroupKind.Squad) is { } a) { aim = new(a.X + 30, a.Z - 30); See(aim, 160); } }); Do(20, () => { }); Mouse(() => Seen(aim), 4); Button(0); Step("attack", 120); /* v0.1.1: no hold */
        ClickName("order.stop"); Step("stop", 60); ClickName("order.hold"); Step("hold", 60); ClickName("order.back"); Step("back", 60); Do(400, () => { }); /* they fall back; a player waits until they stand before he picks them again */
        // v011b note 32: Shift's queue is a step of its own.
        Do(2, () => _app.Hands.Key("Shift", true)); foreach (var far in (float[])[20, 35]) { Mouse(() => Nearest(GroupKind.Squad) is { } g ? Seen(new Vector2(g.X + far, g.Z)) : new Vector2(5), 3); Button(1); } Do(2, () => _app.Hands.Key("Shift", false)); Step("queue", 120);
        Do(2, () => Check(_app.Ui.Where("tutorial.next", out _) is false, "the ghosts step offers Next")); ClickGroup(GroupKind.Squad);
        Do(2, () => { }); Mouse(() => Nearest(GroupKind.Squad) is { } g ? Seen(new Vector2(g.X + 15, g.Z - 10)) : new Vector2(5), 3); Do(2, () => _app.Hands.Button(1, true)); for (var k = 1; k <= 6; k++) { var t = k / 6f; Mouse(() => Nearest(GroupKind.Squad) is { } g ? Seen(new Vector2(g.X + 15, g.Z - 10 + 20 * t)) : new Vector2(5), 3); } Picture("tutorial_ghosts.png", 2); Do(3, () => _app.Hands.Button(1, false)); Step("ghosts", 120);
        Do(2, () => HoldsFire(false, "a squad holds fire before the hold fire step (v011b note 6)")); ClickName("formation.line"); Step("formations", 60); ClickGroup(GroupKind.Squad); Mouse(() => Nearest(GroupKind.Squad) is { } g ? Seen(new Vector2(g.X - 15, g.Z + 10)) : new Vector2(5), 3); Button(1); Step("men", 120); // v011b note 38: one man ordered alone
        Do(2, () => _app.Hands.Key("Ctrl", true)); Press("1"); Do(2, () => _app.Hands.Key("Ctrl", false)); Step("split", 120);
        Picture("tutorial_holdfire.png", 10); Do(30, () => HoldsFire(false, "a squad holds fire before the hold fire step")); ClickName("order.holdfire"); ClickName("order.holdfire"); Step("hold fire", 60);
        Do(2, () => Check(_app.Ui.Where("map.hive", out _), "the goal step has no circle for the Hive on the map")); Picture("tutorial_goal.png", 10); ClickName("tutorial.next"); Do(10, () => { Check(!Tut.On && C.Deeds.Times("tutorial done") == 1, "the tutorial didn't end"); Console.WriteLine($"  the tutorial ended at {C.Time:0} s of the war"); });

        // ---- Every panel's buttons, once.
        Do(2, () => C.ChosenBuilding = -1); ClickBuilding(() => { var s = Ship(); return s with { X = s.X + 6, Z = s.Z + 10 }; });
        Do(5, () => { foreach (var m in W.Makes) if (m.Side == Side.Humans && m.Made != Made.Research) _names.Add("make." + m.Name); });
        PressAll(); ClickName("panel.research"); ClickName("research.artillery"); ClickName("research.add"); ClickName("research.first"); Picture("research_tree.png", 10); ClickName("panel.research"); /* Build 4: the research tree */ ClickName("queue.make.0"); ClickName("rally"); Mouse(() => Seen(new Vector2(Ship().X + 60, Ship().Z)), 3); Button(0); Do(10, () => Check(Ship().RallyX != 0 || Ship().RallyZ != 0, "the meeting point wasn't set"));
        Picture("panel_ship.png", 10);
        ClickName("panel.supply"); Picture("panel_side.png", 10); ClickName("panel.supply"); /* shut again: they would lie over the buildings clicked below */
        ClickBuilding(() => Mine("ammo_works")); Do(5, () => { foreach (var r in W.Recipes) if (r.Building == "ammo_works") _names.Add("recipe." + WarBar.Key(r.Shown)); _names.Add("depot.first"); _names.Add("recipe.none"); }); PressAll(); Picture("panel_works.png", 10);
        Do(2, () => C.Speed = 16); Until(3000, () => Mine("depot") is { Built: >= 1 }, "the supply depot was never finished"); Do(2, () => C.Speed = 1); ClickBuilding(() => Mine("depot")); PressAll(); Picture("panel_depot.png", 10);
        Do(5, () => { foreach (var k in W.BuildingKinds) if (k.Side == Side.Humans && k.CanBuild && k.Locked == "" && k.By("engineers")) _names.Add("build." + k.Name); }); Press("B"); PressAll(escape: true); Picture("panel_bar.png", 10); Press("Escape");
        Do(5, () => { foreach (var n in (string[])["time.1/4", "time.1/2", "time.1x", "time.2x", "time.4x", "time.16x", "time.1x"]) _names.Add(n); }); PressAll();
        Press("F12"); Click("The Hive thinks"); Picture("dev_thoughts.png", 10); Press("F12");
        Press("L"); Picture("map.png", 20); Press("L");

        // ---- The armed vehicle (the owner, 4 December 2026): its recipe in the gun works' panel, the truck made, its label, chosen and sent like a squad.
        // The script unlocks artillery and puts a finished gun works down itself, so as not to wait for research, iron and workers (the rules' own test makes one the long way).
        object? gw = null; var made = Vector2.Zero; const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        Do(2, () =>
        {
            if (C.Battle is not BattleSim sim) { Check(false, "not a war"); return; } var w = typeof(BattleSim).GetField("_w", F)!.GetValue(sim)!; ((HashSet<string>)w.GetType().GetField("Known")!.GetValue(w)!).Add("artillery");
            var s = Ship(); var k = KindNo("gun_works"); for (var r = 60f; r < 400 && gw is null; r += 8) for (var a = 0f; a < MathF.Tau && gw is null; a += 8 / r) { float x = s.X + r * MathF.Cos(a), z = s.Z + r * MathF.Sin(a); if (W.CanBuild(new Order(OrderKind.Build, -1, x, z, x, z + 10, k)).Can) gw = typeof(BattleSim).GetMethod("Place", F)!.Invoke(sim, [k, x, z, 0f, 1f]); }
            Check(gw is not null, "no place for a gun works");
        });
        ClickBuilding(() => gw is null ? null : Mine("gun_works")); ClickName("recipe.gun_truck"); Do(10, () => Check(Mine("gun_works") is { Recipe: >= 0 } m && W.Recipes.First(r => r.Number == m.Recipe).Shown == "Sower", "the gun works wasn't switched to the Sower")); Picture("gun_works_panel.png", 10);
        Do(2, () => { if (gw is not null) typeof(BattleSim).GetMethod("RaiseArmed", F)!.Invoke(C.Battle, [gw]); }); Do(60, () => { });
        Do(2, () => { var v = Nearest(GroupKind.Vehicle); Check(v is { Able: 3 }, $"no gun truck with its crew of three: {v?.Able}"); if (v is { } g) { made = new(g.X, g.Z); Console.WriteLine($"  gun truck: {g.Doing}, {g.Able} of {g.Full}"); } });
        Do(2, () => C.ChosenBuilding = -1); ClickGroup(GroupKind.Vehicle); Do(2, () => Check(Hand.Chosen.Count == 1 && Group(Hand.Chosen.First()).Kind == GroupKind.Vehicle, $"a click on the gun truck chose {Hand.Chosen.Count} groups")); Picture("gun_truck.png", 20);
        var to = Vector2.Zero; Do(2, () => { var s = Ship(); to = made + 45 * Vector2.Normalize(made - new Vector2(s.X, s.Z)); See(to, 120); }); /* the camera on the place, so the click lands on the land and not on a panel */ Do(20, () => { }); Mouse(() => Seen(to), 4); Button(1); Do(3, () => { var v = Nearest(GroupKind.Vehicle); Console.WriteLine($"  right click at {Seen(to)} on a window of {_app.Ui.Size}; chosen {string.Join(",", Hand.Chosen)}; the truck goes to {v?.ToX:0},{v?.ToZ:0}, sent to {to.X:0},{to.Y:0}"); }); Do(500, () => { });
        Do(2, () => { var v = Nearest(GroupKind.Vehicle); var gone = v is { } g ? Vector2.Distance(new(g.X, g.Z), made) : 0; Console.WriteLine($"  gun truck after a right click: {gone:0} m, {v?.Doing}, now {Vector2.Distance(new(v?.X ?? 0, v?.Z ?? 0), to):0} m from where it was sent"); Check(gone > 20, $"the gun truck moved {gone:0} m when told to go 45 m"); }); Picture("gun_truck_moved.png", 10);

        // ---- Fast time stops by itself when a fight begins.
        Do(2, () => C.Speed = 1); ClickName("time.64x"); Do(120, () => Console.WriteLine($"  at 64x: {C.Speed}x, {C.Time:0} s of war"));
        Do(2, () => { if (C.Battle is ICheatable k && Nearest(GroupKind.Squad) is { } g) { var bug = -1; for (var i = 0; i < k.Puttable.Count; i++) if (k.Puttable[i].Side == Side.Bugs) { bug = i; break; } Console.WriteLine("  " + k.Do(new Cheat(CheatKind.Put, bug, 20, g.X + 25, g.Z))); C.Battle.Give(new Order(OrderKind.Attack, g.Number, g.X + 25, g.Z)); } });
        Until(2400, () => C.Speed == 1 && _app.Stopped != "", "fast time didn't stop when the fight began"); Do(2, () => Console.WriteLine($"  fast time stopped: {_app.Stopped}")); Picture("fast_stopped.png", 5);

        // ---- A New war page setting reaches the war, and a save keeps it.
        ToMenu(); Click("New war"); Do(30, () => { }); Mouse(() => Where("New war") + new Vector2(100, 300)); Do(30, () => _app.Hands.Wheel(-20)); Do(10, () => { });
        Mouse(() => Where("Hive's link (m)") + new Vector2(360, 0)); Button(0); Do(2, () => _app.Hands.Type("1500")); Press("Enter"); Picture("newwar_sides.png", 10); Click("Begin");
        Until(3000, () => _app.Battles == 3 && _app.Context?.War is not null && !_app.Menu.Open, "the new war never began"); Do(30, () => Check(MathF.Abs(W.War.Link - 1500) < 1, $"the link is {W.War.Link} m, not 1500"));
        Do(2, () => _app.Hands.Key("Ctrl", true)); Press("S"); Do(2, () => _app.Hands.Key("Ctrl", false)); Do(240, () => { }); Press("F9");
        Until(3000, () => _app.Battles == 4 && _app.Context?.War is not null, "the save didn't load"); Do(30, () => Check(MathF.Abs(W.War.Link - 1500) < 1, $"after loading, the link is {W.War.Link} m, not 1500"));
        ToMenu(); Click("Quit"); Do(5, () => { });
    }

    /// <summary>Whether our squads hold their fire, as GroupInfo.HoldsFire says. The stand-in rules don't fill it yet (HANDS does): then it is only said.</summary>
    private void HoldsFire(bool want, string what)
    {
        var any = false; var all = true; var n = 0; foreach (ref readonly var g in C.Sight!.Groups) if (g.Side == Side.Humans && g.Kind == GroupKind.Squad && g.Able > 0) { n++; any |= g.HoldsFire; all &= g.HoldsFire == want; }
        if (!any && want) { Console.WriteLine($"  NOTE: the rules don't say whether squads hold fire yet ({n} squads); not checked"); return; } Check(all, what);
    }
    private readonly List<string> _names = []; private string[] _pressing = [];
    /// <summary>Every name in the list pressed once, in turn; Escape after each if they pick something up. The list is made while the script runs, so there are places for 28.</summary>
    private void PressAll(bool escape = false)
    {
        Do(1, () => { _pressing = [.. _names.Distinct()]; _names.Clear(); Console.WriteLine($"  pressing {string.Join(", ", _pressing)}"); });
        for (var i = 0; i < 28; i++)
        {
            var k = i; bool Has() => k < _pressing.Length;
            Do(6, () => { if (!Has()) return; if (_app.Ui.Where(_pressing[k], out var p)) _app.Hands.Move((p.At + new Vector2(MathF.Min(p.Size.X / 2, 30), p.Size.Y / 2)) * _app.Ui.Scale); else Check(false, $"\"{_pressing[k]}\" is not on the window"); });
            Do(2, () => { if (Has()) _app.Hands.Button(0, true); }); Do(3, () => { if (Has()) _app.Hands.Button(0, false); });
            Do(6, () => { if (Has() && C.Deeds.Times("press " + _pressing[k]) == 0) Check(false, $"\"{_pressing[k]}\" was not pressed"); if (Has() && escape && C.Planning >= 0) _app.Hands.Key("Escape", true); }); Do(2, () => _app.Hands.Key("Escape", false));
        }
    }
}
