using System.Globalization;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// --play-smoke FOLDER --script FILE: a player's hands from a text file, one thing a line, for trying things nobody wrote a check for. 60 frames are a second.
// Places on the window are shares of it (0.5 0.5 is the middle), places on the land are metres. "crowd" instead of metres is the biggest lot of bugs clear of our own.
//   wait FRAMES | until SECONDS (of battle) | key NAME [FRAMES] | down NAME | up NAME | type WORDS | mouse X Y | wheel N | left | right | double | lefthold FRAMES | drag X Y X Y | rightdown | rightup (Build 5: the right button held where the mouse is, for aiming down the sights)
//   click WORDS | beside X Y WORDS (clicks that far from the words) | pull X Y DX WORDS (drags a handle) | look X Z WIDTH [YAW] | squad N | nearbug N | land X Z | landdrag X Z X Z | salvo HALF
//   real (from here on a frame takes the time it really took, as for a player, and the clock starts) | minutes N (until that clock says N minutes)
//   replay [FILE] | size W H | speed S | begin NUMBER BUGS PEOPLE | pic NAME | state | words | say WORDS | dump FILE
public sealed partial class PlaySmoke
{
    /// <summary>The text file to play from, instead of the fixed script.</summary>
    public string? Script { get; init; }

    private void Read(string file)
    {
        foreach (var raw in File.ReadLines(file))
        {
            var line = raw.Trim(); if (line == "" || line[0] == '#') continue; var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries); float F(int i) => float.Parse(w[i], CultureInfo.InvariantCulture); int N(int i) => int.Parse(w[i], CultureInfo.InvariantCulture); string Rest(int i) => string.Join(' ', w[i..]);
            Vector2 Window(int i) => _app.Ui.Size * new Vector2(F(i), F(i + 1)); Do(0, () => Console.WriteLine($"> {line}"));
            switch (w[0])
            {
                case "wait": Do(N(1), () => { }); break; case "until": Until(60000, () => C.Time >= F(1) || ((BattleSim)C.Battle).End != BattleEnd.None, line); break; case "key": Hold(w[1], w.Length > 2 ? N(2) : 2); break;
                case "down": Do(2, () => _app.Hands.Key(w[1], true)); break; case "up": Do(2, () => _app.Hands.Key(w[1], false)); break; case "type": Do(2, () => _app.Hands.Type(Rest(1))); break; case "mouse": Mouse(() => Window(1), 3); break; case "wheel": Do(40, () => _app.Hands.Wheel(F(1))); break;
                case "left": Button(0); break; case "right": Button(1); break; case "double": Button(0, 1); Button(0, 1); break; case "lefthold": Do(N(1), () => _app.Hands.Button(0, true)); Do(3, () => _app.Hands.Button(0, false)); break; case "rightdown": Do(2, () => _app.Hands.Button(1, true)); break; case "rightup": Do(3, () => _app.Hands.Button(1, false)); break; case "drag": Drag(() => Window(1), () => Window(3)); break;
                case "click": Click(Rest(1)); break; case "beside": Mouse(() => Where(Rest(3)) + new Vector2(F(1), F(2)), 3); Button(0); break;
                case "pull": Mouse(() => Where(Rest(4)) + new Vector2(F(1), F(2)), 3); Do(3, () => _app.Hands.Button(0, true)); Mouse(() => Where(Rest(4)) + new Vector2(F(1) + F(3), F(2)), 5); Do(3, () => _app.Hands.Button(0, false)); break;
                case "look": Do(2, () => { if (w[1] == "crowd") See(Crowd(40) ?? new Vector2(-150, 0), F(2), w.Length > 3 ? F(3) : 90); else See(new Vector2(F(1), F(2)), F(3), w.Length > 4 ? F(4) : 90); }); break;
                case "squad": Do(1, () => { if (Someone(N(1) - 1) is { } b) See(new((float)b.X, (float)b.Z), C.Camera.ViewWidthMetres, C.Camera.YawDeg); }); Mouse(() => Someone(N(1) - 1) is { } b ? Seen(new((float)b.X, (float)b.Z), b.Lift + 0.9f) : new Vector2(5), 2); break;
                case "nearbug": Mouse(() => { var g = Group(N(1) - 1); BodyView best = default; var least = double.MaxValue; foreach (ref readonly var b in C.Battle.Bodies) if (b.Side == Side.Bugs && b.Act != Act.Dead && (b.X - g.X) * (b.X - g.X) + (b.Z - g.Z) * (b.Z - g.Z) is var d && d < least) { least = d; best = b; } Console.WriteLine($"  bug {best.Id}, {Math.Sqrt(least):0} m away"); return Seen(new((float)best.X, (float)best.Z), best.Lift + 0.6f); }, 2); break;
                case "land": Mouse(() => Seen(new Vector2(F(1), F(2))), 3); break; case "landdrag": Drag(() => Seen(new Vector2(F(1), F(2))), () => Seen(new Vector2(F(3), F(4)))); break;
                case "salvo": { var at = Vector2.Zero; Do(2, () => { at = Crowd(60) ?? new Vector2(-150, 0); See(at, 150); Console.WriteLine($"  the crowd is at {at}"); }); Drag(() => Seen(at - new Vector2(0, F(1))), () => Seen(at + new Vector2(0, F(1)))); break; }
                case "speed": Do(1, () => C.Speed = F(1)); break; case "begin": Do(60, () => C.Begin(new PlaySetup(ulong.Parse(w[1], CultureInfo.InvariantCulture), N(2), N(3)))); break;
                case "pic": Picture(w[1] + ".png", 2); break; case "state": Do(1, State); break; case "words": Do(1, () => _app.Ui.Seen!.Clear()); Do(1, () => { }); Do(1, () => Console.WriteLine("  on the window: " + string.Join(" | ", _app.Ui.Seen!.Keys))); break; case "real": Do(1, () => { RealTime = true; _bClock.Restart(); }); break; case "minutes": Until(int.MaxValue, () => Now >= F(1) * 60, line); break; /* v0.3.10: ten minutes by the clock, not in frames */ case "say": break; case "replay": Do(60, () => _app.Replay(w.Length > 1 ? Rest(1) : C.Watch.Report!.File)); break; case "size": Do(20, () => _window.Size = new Brutal.Numerics.int2(N(1), N(2))); break;
                default: if (ForWar(w) || ForHands(w) || ForBreak(w)) break; throw new FormatException($"The script says \"{line}\", which is nothing.");
            }
        }
        Do(1, () => { if (_app.Menu.Open && _app.Menu.Shown != PlayMenu.Page.None) _app.Menu.Shown = PlayMenu.Page.None; }); Do(2, () => _app.Quit());
    }

    private BodyView? Someone(int squad, int nth = 0) { foreach (ref readonly var b in C.Battle.Bodies) if (b.Side == Side.Humans && !(b.Act == Act.Dead || b.Downed) && C.Battle.GroupOf(b.Id) == squad && nth-- == 0) return b; return null; }

    private void State()
    {
        if (C.Battle is not BattleSim s) { Console.WriteLine(FormattableString.Invariant($"  looks at {Map.X:0},{Map.Y:0} from {C.Camera.ViewWidthMetres:0} m; in hand: {string.Join(' ', Hand.Chosen.Select(n => n + 1))}; building {C.ChosenBuilding}")); return; } Console.WriteLine(FormattableString.Invariant($"  {C.Time:0.0} s at {C.Speed}x, {_app.Fps:0} fps, people {s.Tally.Men}, down {s.Tally.Down}, bugs {s.Tally.Bugs}, end {s.End}; looks at {Map.X:0},{Map.Y:0} from {C.Camera.ViewWidthMetres:0} m, {C.Camera.YawDeg:0} degrees; menu {_app.Menu.Open}; in hand: {(_app.Parts.OfType<Commands>().FirstOrDefault() is { } hand ? string.Join(' ', hand.Chosen.Select(n => n + 1)) : "-")}")); /* v0.3.7: Spectate has no hand */
        Measured(s); // v0.3.7 (pace, F19)
        foreach (var g in Groups().Where(g => g.Side == Side.Humans)) { var f = C.Battle.Firing(g.Number); Console.WriteLine(FormattableString.Invariant($"    {g.Number + 1,2} {g.Kind,-9} {g.X,5:0},{g.Z,5:0} -> {g.ToX,5:0},{g.ToZ,5:0}  {g.Able,2}/{g.Full,2} ammo {g.Ammo:0.00} nerve {g.Nerve:0.00} {(g.Player ? "YOURS" : "pc   ")} {g.Doing}{(f.Busy ? FormattableString.Invariant($" | fires at {f.X:0},{f.Z:0} - {f.ToX:0},{f.ToZ:0}, lands in {f.Lands:0.0} of {f.Of:0.0}, {f.Left} left") : "")}")); }
    }

    /// <summary>v0.3.7 (pace, F19): the F12 panel's numbers in the state line (the card's passes, the processor's parts, the worst frame lately), the rules' clocks, fast time,
    /// the uploads by buffer, the card's waits, and each part's own line (the crowd's has the ragdolls' step). Measuring only.</summary>
    private void Measured(BattleSim s)
    {
        var w = C.Watch; var card = w.Card(); var worst = 0.0; var sum = 0.0; var n = w.Count; for (var i = 0; i < n; i++) { var ms = w.Frame(i).Ms; worst = Math.Max(worst, ms); sum += ms; }
        Console.WriteLine(FormattableString.Invariant($"  card ms: {card.Sum(p => p.Ms):0.00} in all: {string.Join(", ", card.Where(p => p.Ms >= 0.05).OrderByDescending(p => p.Ms).Select(p => FormattableString.Invariant($"{p.Name} {p.Ms:0.00}")))}"));
        Console.WriteLine(FormattableString.Invariant($"  processor ms a frame: {string.Join(", ", w.Usual().Where(p => p.Ms >= 0.05).OrderByDescending(p => p.Ms).Select(p => FormattableString.Invariant($"{p.Name} {p.Ms:0.00}")))}; the last {n} frames {sum / Math.Max(1, n):0.0} ms each, the worst {worst:0.0} ms"));
        Console.WriteLine("  " + s.Measures()); Console.WriteLine("  " + _app.Measures()); foreach (var (name, line) in w.Parts()) Console.WriteLine($"  {name}: {line}");
    }
}
