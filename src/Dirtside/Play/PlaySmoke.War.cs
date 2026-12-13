using System.Globalization;
using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

// More words for the scripts of PlaySmoke.Script.cs, for looking at a whole planet:
//   to KIND WIDTH [YAW] (looks at the first building of that kind) | film NAME PICTURES EVERY (a picture every so many frames, while the script goes on) | notches N EVERY (turns the wheel one notch at a time)
//   keep on / keep off (from on to off: how far the land under the cursor strayed, and the longest jump of the width from one frame to the next) | measure FRAMES WORDS | clock on / clock off WORDS (the same for whatever happens in between, with the slowest frames) | all on / all off (the bugs nobody sees are shown too) | fast X Z WIDTH (glides there as a click on the map does)
public sealed partial class PlaySmoke
{
    private string _film = ""; private int _filmLeft, _filmEvery, _filmFrame, _filmNo, _measureLeft; private string _measured = ""; private readonly List<(double Ms, float Width, string Part, double PartMs)> _slowest = []; private readonly List<double> _ms = [], _card = []; private readonly System.Text.StringBuilder _each = new(); private int _eachNo; /* v0.3.11: every frame of a clock, for the evenness of the picture */ private readonly Dictionary<string, double> _passes = [];
    private Vector2? _kept; private float _strayed, _jumped, _wasWidth; private bool _keeps;

    private bool ForWar(string[] w)
    {
        float F(int i) => float.Parse(w[i], CultureInfo.InvariantCulture); int N(int i) => int.Parse(w[i], CultureInfo.InvariantCulture);
        switch (w[0])
        {
            // join: "f12 all" opens F12 with every box of what is shown on the ground ticked; "labels" checks that no two labels drawn in the last frame overlap;
            // "bugs N R" puts N bugs in lots of 1000 on a ring R m round the ship.
            case "f12": Do(2, () => { if (_app.Parts.OfType<DevPart>().FirstOrDefault() is not { } dev) { Check(false, "f12: no war is running"); return; } dev.Open = true; foreach (var f in typeof(DevPart).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)) if (f.FieldType == typeof(bool) && f.Name is "_groups" or "_going" or "_targets" or "_sight" or "_danger" or "_paths" or "_net" or "_circles" or "_links" or "_shells") f.SetValue(null, w.Length < 2 || w[1] == "all"); }); return true;
            case "labels": Do(1, () => { if (NoWar("labels")) return; var d = C.Labels.Drawn; var over = 0; for (var i = 0; i < d.Length; i++) for (var j = i + 1; j < d.Length; j++) if (d[i].X < d[j].Z - 0.5f && d[j].X < d[i].Z - 0.5f && d[i].Y < d[j].W - 0.5f && d[j].Y < d[i].W - 0.5f) over++; Console.WriteLine($"  labels: {C.Labels.Asked} asked, {C.Labels.Shown} shown, {d.Length} drawn, {over} overlapping, {C.Camera.ViewWidthMetres:0} m wide"); Check(over == 0, $"{over} labels overlap"); }); return true;
            case "bugs": Do(2, () => { if (NoWar("bugs") || C.Battle is not ICheatable k || C.War is not { } war) return; war.Building(war.War.Ours, out var ship); var kind = -1; for (var i = 0; i < k.Puttable.Count; i++) if (k.Puttable[i].Side == Side.Bugs) { kind = i; break; } var lots = Math.Max(1, N(1) / 1000); for (var l = 0; l < lots; l++) { var a = MathF.Tau * l / lots; Console.WriteLine("  " + k.Do(new Cheat(CheatKind.Put, kind, 1000, ship.X + F(2) * MathF.Cos(a), ship.Z + F(2) * MathF.Sin(a)))); } }); return true;
            case "to": Do(2, () => { if (_app.Context?.War is not { } s) { Check(false, $"to {w[1]}: no war is running"); return; } var all = new BuildingNow[512]; var n = s.CopyBuildings(all); var kinds = s.BuildingKinds; for (var i = 0; i < n; i++) if (kinds[all[i].Kind].Name == w[1]) { See(new(all[i].X, all[i].Z), F(2), w.Length > 3 ? F(3) : 90); return; } Check(false, $"there is no {w[1]}"); }); return true;
            case "film": Do(1, () => { _film = w[1]; _filmLeft = N(2); _filmEvery = N(3); _filmFrame = _filmNo = 0; }); return true;
            case "notches": for (var i = 0; i < Math.Abs(N(1)); i++) Do(N(2), () => _app.Hands.Wheel(Math.Sign(N(1)))); return true;
            case "keep": Do(1, () => { if (NoWar("keep")) return; _keeps = w[1] == "on"; if (_keeps) { _kept = null; _strayed = _jumped = 0; _wasWidth = C.Camera.ViewWidthMetres; } else { Console.WriteLine(FormattableString.Invariant($"  the land under the cursor strayed {_strayed:0.00} points at most; the width changed by {_jumped * 100:0.0}% at most from one frame to the next; now {C.Camera.ViewWidthMetres:0.0} m")); Check(_strayed < 3, $"the land under the cursor strayed {_strayed} points"); Check(_jumped < 0.12f, $"the zoom jumped {_jumped}"); } }); return true;
            case "measure": Do(N(1), () => { if (NoWar("measure")) return; _ms.Clear(); _card.Clear(); _passes.Clear(); _measureLeft = N(1); _measured = string.Join(' ', w[2..]); }); Do(1, () => { if (_app.Context is not null) Measured(); }); return true;
            case "all": Do(1, () => { if (!NoWar("all") && C.Battle is Dirtside.Sim.Battle.BattleSim b) b.ShowAll = w[1] == "on"; }); return true;
            case "clock": Do(1, () => { if (NoWar("clock")) return; if (w[1] == "on") { _ms.Clear(); _card.Clear(); _passes.Clear(); _measureLeft = int.MaxValue; _slowest.Clear(); _each.Clear(); } else { _measureLeft = 0; _measured = string.Join(' ', w[2..]); Measured(); File.WriteAllText(Path.Combine(folder, $"frames {++_eachNo}.txt"), "frame ms, ms the picture went on, longest part ms, its name: " + _measured + "\n" + _each); Console.WriteLine($"    slowest: {string.Join("; ", _slowest.OrderByDescending(x => x.Ms).Take(6).Select(x => FormattableString.Invariant($"{x.Ms:0} ms at {x.Width:0} m ({x.Part} {x.PartMs:0})")))}"); } }); return true;
            case "fast": Do(2, () => { if (!NoWar("fast")) C.Go(new Vector2(F(1), F(2)), F(3)); }); return true;
            default: return false;
        }
    }

    // v0.3.3 (v033-playtest, P10): a war word run while no war is running (the menu) is a WRONG line, not a crash.
    private bool NoWar(string word) { if (_app.Context?.War is not null) return false; Check(false, $"{word}: no war is running"); return true; }

    /// <summary>After every frame.</summary>
    private void Watch()
    {
        if (_app.Context is null) return; if (_filmLeft > 0 && _capture is null) { if (_filmFrame++ % _filmEvery == 0) { _filmLeft--; _capture = FormattableString.Invariant($"{_film}_{_filmNo++:000}.png"); _app.Window.RequestCapture(); } }
        if (_measureLeft > 0) { _measureLeft--; var f = C.Watch.Frame(0); _ms.Add(f.Ms); _each.Append(FormattableString.Invariant($"{f.Ms:0.0}\t{(C.Live.Time - C.Live.PreviousTime) * 1000:0.0}\t{f.PartMs:0.0}\t{f.Part}\t{Math.Round(C.Live.TickTime * ISimView.TicksPerSecond)}\t{string.Join(' ', C.Watch.Card().Select(p => FormattableString.Invariant($"{p.Name}={p.Ms:0.00}")))}\n")); if (f.Ms > 25) _slowest.Add((f.Ms, C.Camera.ViewWidthMetres, f.Part, f.PartMs)); var card = C.Watch.Card(); _card.Add(card.Sum(p => p.Ms)); foreach (var (n, v) in card) _passes[n] = _passes.GetValueOrDefault(n) + v; }
        if (!_keeps) return; var width = C.Camera.ViewWidthMetres; _jumped = MathF.Max(_jumped, MathF.Abs(MathF.Log(width / _wasWidth))); var still = width == _wasWidth; _wasWidth = width; var m = _app.Hands.At / _app.Ui.Scale;
        if (_kept is { } k && _app.Ui.Project!(k, 0, out var at)) { if (_kept is not null && !still) _strayed = MathF.Max(_strayed, Vector2.Distance(at, m)); } if (still || _kept is null) _kept = C.Ground(m);
    }

    private void Measured()
    {
        static double Worst(List<double> v) => v.OrderByDescending(x => x).Take(Math.Max(1, v.Count / 100)).Average(); if (_ms.Count == 0) return; var usual = C.Watch.Usual().Where(p => p.Ms > 0.15).OrderByDescending(p => p.Ms).ToArray(); var idle = usual.Where(p => p.Name is "waiting for the screen" or "the card" || p.Name.StartsWith("outside", StringComparison.Ordinal)).Sum(p => p.Ms);
        Console.WriteLine(FormattableString.Invariant($"  {_measured}: {C.Battle.Bodies.Length} bodies; frame {_ms.Average():0.0} ms on average, worst 1% {Worst(_ms):0.0} (the window waits for the screen); card {_card.Average():0.0} ms, worst 1% {Worst(_card):0.0}; processor {usual.Sum(p => p.Ms) - idle:0.0} ms"));
        Console.WriteLine($"    card: {string.Join(", ", _passes.Select(p => FormattableString.Invariant($"{p.Key} {p.Value / _ms.Count:0.00}")))}"); Console.WriteLine($"    frame: {string.Join(", ", usual.Select(p => FormattableString.Invariant($"{p.Name} {p.Ms:0.00}")))}");
    }
}
