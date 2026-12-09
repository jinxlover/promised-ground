using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// Words for the scripts of PlaySmoke.Script.cs, for the hands (tools/hands.smoke.txt). Squads here are counted among soldiers' squads only: "1" is the first squad of soldiers.
//   layout classic|wasd | mark (remembers the deeds and the view) | did WORDS (that deed happened since the mark) | tried WORDS (only says whether)
//   doing N WORDS | queued N K | holdsfire N on|off | chosen N | chosenmore N | moved | still | hand WORDS (the state of the hands) | mapopen on|off
//   near N DX DZ (the mouse there, metres from squad N's middle) | rdrag N DX DZ DX DZ (the right button down at one, dragged to the other, ghosts checked, let go) | rface N DX DZ (right-drag from a man of squad N) | ghosts (some are shown now)
public sealed partial class PlaySmoke
{
    private readonly Dictionary<string, int> _marked = []; private Vector2 _markedAt;

    private GroupInfo Soldiers(int n) { var all = Groups().Where(g => g.Side == Side.Humans && g.Kind == GroupKind.Squad && g.Able > 0).OrderBy(g => g.Number).ToArray(); return all[Math.Clamp(n - 1, 0, all.Length - 1)]; }
    private Vector2 Near(int n, float dx, float dz) { var g = Soldiers(n); return Seen(new Vector2(g.X + dx, g.Z + dz)); }

    private bool ForHands(string[] w)
    {
        float F(int i) => float.Parse(w[i], CultureInfo.InvariantCulture); int N(int i) => int.Parse(w[i], CultureInfo.InvariantCulture); string Rest(int i) => string.Join(' ', w[i..]);
        switch (w[0])
        {
            case "layout": Do(2, () => { var wasd = w[1] == "wasd"; _app.Remember(_app.Settings with { Wasd = wasd, KeysAsked = true }); C.Map.Use(wasd, _app.Settings.Keys ?? []); Console.WriteLine($"  layout {(wasd ? "WASD" : "Classic")}: attack {C.Map["attack"]}, stop {C.Map["stop"]}"); }); return true;
            case "inwar": Until(4000, () => _app.Context?.War is not null && !_app.Menu.Open, "the war never began"); Do(30, () => { }); return true;
            case "strip": Do(2, () => { var (n, cols, rows, cell, at) = Hand.StripShape; Console.WriteLine($"  strip: {n} cells in {rows} rows of {cols}, each {cell.X:0} x {cell.Y:0} points"); Check(n >= N(1), $"only {n} cells on the strip"); Check(cell.X >= 30 && at.X >= 0 && at.X + cols * cell.X <= _app.Ui.Size.X + 1 && at.Y > _app.Ui.Size.Y * 0.5f, "the strip doesn't fit, or its cells are too narrow to read"); }); return true;
            case "mark": Do(1, () => { _marked.Clear(); foreach (var d in Known) _marked[d] = C.Deeds.Times(d); _markedAt = Map; }); return true;
            case "did": Do(2, () => { var d = Rest(1); var now = C.Deeds.Times(d); Check(now > _marked.GetValueOrDefault(d), $"[{(C.Map.Wasd ? "WASD" : "Classic")}] '{d}' didn't happen (last deed: {C.Deeds.Last})"); _marked[d] = now; }); return true;
            case "tried": Do(2, () => { var d = Rest(1); Console.WriteLine($"  '{d}': {(C.Deeds.Times(d) > _marked.GetValueOrDefault(d) ? "yes" : "no")}"); _marked[d] = C.Deeds.Times(d); }); return true;
            case "doing": Do(2, () => { var g = Soldiers(N(1)); Check(g.Doing.StartsWith(Rest(2), StringComparison.Ordinal), $"[{(C.Map.Wasd ? "WASD" : "Classic")}] squad {g.Number + 1} is '{g.Doing}', not '{Rest(2)}'"); }); return true;
            case "queued": Do(2, () => { var g = Soldiers(N(1)); var q = new Order[8]; var n = C.Battle.CopyQueue(g.Number, q); Check(n == N(2), $"squad {g.Number + 1} has {n} orders waiting, not {N(2)}"); }); return true;
            case "holdsfire": Do(2, () => { var g = Soldiers(N(1)); Check(g.HoldsFire == (w[2] == "on"), $"squad {g.Number + 1}: hold fire is {g.HoldsFire}"); }); return true;
            case "chosen": Do(2, () => Check(Hand.Chosen.Count == N(1), $"{Hand.Chosen.Count} groups in hand, not {N(1)}")); return true;
            case "chosenmore": Do(2, () => Check(Hand.Chosen.Count >= N(1), $"{Hand.Chosen.Count} groups in hand, fewer than {N(1)}")); return true;
            case "moved": Do(2, () => Check(Vector2.Distance(Map, _markedAt) > 5, $"[{(C.Map.Wasd ? "WASD" : "Classic")}] the view didn't move")); return true;
            case "still": Do(2, () => Check(Vector2.Distance(Map, _markedAt) < 2, $"[{(C.Map.Wasd ? "WASD" : "Classic")}] the view moved {Vector2.Distance(Map, _markedAt):0} m")); return true;
            case "hand": Do(2, () => Check(Hand.HandNow == w[1], $"the hands are {Hand.HandNow}, not {w[1]}")); return true;
            case "mapopen": Do(2, () => Check(C.MapOpen == (w[1] == "on"), $"the map is {(C.MapOpen ? "open" : "shut")}")); return true;
            case "near": Mouse(() => Near(N(1), F(2), F(3)), 3); return true;
            case "ghosts": Do(2, () => Check(Hand.GhostCount > 0, "no ghosts are shown")); return true;
            case "rdrag":
                Mouse(() => Near(N(1), F(2), F(3)), 3); Do(2, () => _app.Hands.Button(1, true)); for (var k = 1; k <= 6; k++) { var t = k / 6f; Mouse(() => Vector2.Lerp(Near(N(1), F(2), F(3)), Near(N(1), F(4), F(5)), t), 3); }
                Do(1, () => { Check(Hand.GhostCount > 0, "no ghosts while the right button is dragged"); Console.WriteLine($"  {Hand.GhostCount} ghosts"); }); Do(3, () => _app.Hands.Button(1, false)); return true;
            case "rdown": Mouse(() => Near(N(1), F(2), F(3)), 3); Do(2, () => _app.Hands.Button(1, true)); return true;
            case "rmove": for (var k = 1; k <= 6; k++) Mouse(() => Near(N(1), F(2), F(3)), 2); return true;
            case "rup": Do(3, () => _app.Hands.Button(1, false)); return true;
            case "rface":
                Mouse(() => Someone(Soldiers(N(1)).Number) is { } b ? Seen(new((float)b.X, (float)b.Z), b.Lift + 0.9f) : new Vector2(5), 3); Do(2, () => _app.Hands.Button(1, true)); Mouse(() => Near(N(1), F(2), F(3)), 6); Do(3, () => _app.Hands.Button(1, false)); return true;
            case "seeman": Do(1, () => { if (Someone(Soldiers(N(1)).Number, N(2)) is { } b) See(new((float)b.X, (float)b.Z), F(3), C.Camera.YawDeg); }); Mouse(() => Someone(Soldiers(N(1)).Number, N(2)) is { } b ? Seen(new((float)b.X, (float)b.Z), b.Lift + 0.9f) : new Vector2(5), 3); return true; // v0.1.5 (fp): the nth man of a squad (0: its first), for T
            case "seesquad": Do(1, () => { if (Someone(Soldiers(N(1)).Number) is { } b) See(new((float)b.X, (float)b.Z), F(2), C.Camera.YawDeg); }); Mouse(() => Someone(Soldiers(N(1)).Number) is { } b ? Seen(new((float)b.X, (float)b.Z), b.Lift + 0.9f) : new Vector2(5), 3); return true;
            case "seerole": Do(1, () => { if (OfRole(N(1)) is { } b) See(new((float)b.X, (float)b.Z), F(2), C.Camera.YawDeg); else Console.WriteLine($"  no living man of role {w[1]}"); }); Mouse(() => OfRole(N(1)) is { } b ? Seen(new((float)b.X, (float)b.Z), b.Lift + 0.9f) : new Vector2(5), 3); return true; // v0.1.5 (fp): the first living soldier of a role (Battle/State.cs numbers: 5 launcher, 17 flamer, 19 marksman), for T
            case "seeofficer": Do(1, () => { if (Officer() is { } b) See(new((float)b.X, (float)b.Z), F(1), C.Camera.YawDeg); else Console.WriteLine("  no living officer"); }); Mouse(() => Officer() is { } b ? Seen(new((float)b.X, (float)b.Z), b.Lift + 0.9f) : new Vector2(5), 2); return true; // v0.1.5 (fp, round 12): the first living officer (BodyView.Officer), for T and the commander's view
            case "putmen": Do(2, () => { var g = Soldiers(1); if (C.Battle is not ICheatable k) { Console.WriteLine("  no cheats in this battle"); return; } var what = -1; for (var i = 0; i < k.Puttable.Count; i++) if (k.Puttable[i].Name == w[1].Replace('_', ' ')) what = i; Check(what >= 0, $"nobody is called {w[1]}"); if (what >= 0) Console.WriteLine("  " + k.Do(new Cheat(CheatKind.Put, what, N(2), g.X + F(3), g.Z + F(4)))); }); return true; // v0.1.5 (fp): kit soldiers beside the first squad, for T
            case "leave": Do(2, () => { _leaving = C.Direct != DirectView.None; if (_leaving) _app.Hands.Key("Escape", true); else Console.WriteLine("  not driving: nothing to leave"); }); Do(2, () => { if (_leaving) _app.Hands.Key("Escape", false); }); return true; // v0.1.5 (fp): Esc only while driving (else it opens the menu and every later T is lost)
            case "driving": Do(2, () => { var s = C.Battle.Steering(); Console.WriteLine($"  driving: body {s.Body}, view {C.Direct}{(s.Why.Length > 0 ? ", why: " + s.Why : "")}"); Check(s.Body >= 0, $"nobody is driven ({s.Why})"); }); return true;
            default: return false;
        }
    }

    private bool _leaving;
    private BodyView? Officer() { foreach (ref readonly var b in C.Battle.Bodies) if (b.Side == Side.Humans && b.Officer && b.Act is not (Act.Dead or Act.Wounded) && b.Within < 0 && b.Carrier < 0) return b; return null; }
    private BodyView? OfRole(int role) { foreach (ref readonly var b in C.Battle.Bodies) if (b.Side == Side.Humans && b.Act is not (Act.Dead or Act.Wounded) && b.Role == role && b.Within < 0 && b.Carrier < 0) return b; return null; }

    private static readonly string[] Known = ["order move", "order attack", "order stop", "order hold", "order holdfire", "order patrol", "order back", "order face", "order follow", "ghosts", "formation line", "formation loose", "formation column", "formation ring", "formation auto",
        "group save", "group pick", "group add", "select squad", "select army", "idle squad", "idle engineers", "next kind", "press order.stop", "press formation.line", "press keys.wasd"];
}
