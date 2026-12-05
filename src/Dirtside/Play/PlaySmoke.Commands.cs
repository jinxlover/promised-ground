using System.Diagnostics;
using System.Numerics;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// Commanding by the same script, in the real window; and ten minutes of it at the speed of a player's clock.
public sealed partial class PlaySmoke
{
    private Commands Hand => _app.Parts.OfType<Commands>().First();
    private GroupInfo[] Groups() { var g = new GroupInfo[512]; return g[..C.Battle.CopyGroups(g)]; }
    private GroupInfo Group(int number) => Groups().First(g => g.Number == number);
    private Vector2 Seen(Vector2 map, float lift = 0) => _app.Ui.Project!(map, lift, out var p) ? p : new Vector2(5);
    private void See(Vector2 map, float width, float yaw = 90) => _app.Look(map, width, yaw);
    private void Drag(Func<Vector2> from, Func<Vector2> to, Action? between = null) { Mouse(from, 3); Do(3, () => _app.Hands.Button(0, true)); Mouse(() => (from() + to()) / 2, 3); Mouse(to, 3); between?.Invoke(); Do(3, () => _app.Hands.Button(0, false)); }

    /// <summary>A soldier of an infantry squad, the nearest to the line's middle.</summary>
    private BodyView Somebody()
    {
        var squads = Groups().Where(g => g is { Side: Side.Humans, Kind: GroupKind.Squad, Able: > 4 }).Select(g => g.Number).ToHashSet(); BodyView best = default; var least = double.MaxValue;
        foreach (ref readonly var b in C.Battle.Bodies) if (b.Side == Side.Humans && b.Act is not (Act.Dead or Act.Wounded) && squads.Contains(C.Battle.GroupOf(b.Id)) && Math.Abs(b.Z) + Math.Abs(b.X) * 0.5 is var d && d < least) { least = d; best = b; }
        return best;
    }

    /// <summary>The middle of the bugs that are furthest from our own people among those near the line, or null.</summary>
    private Vector2? Crowd(float clear)
    {
        var men = new List<Vector2>(); foreach (ref readonly var b in C.Battle.Bodies) if (b.Side == Side.Humans && b.Act != Act.Dead) men.Add(new((float)b.X, (float)b.Z));
        foreach (var h in Groups().Where(g => g is { Side: Side.Bugs, Able: > 15 }).OrderBy(g => Math.Abs(g.Z) + Math.Abs(g.X))) { var at = new Vector2(h.X, h.Z); if (men.Count > 0 && men.Min(m => Vector2.Distance(m, at)) > clear) return at; }
        return null;
    }

    private void Commanding()
    {
        var him = default(BodyView); Vector2 at = default, stood = default, target = default; var guns = -1; var squad = -1; var men = Array.Empty<int>(); Vector2 Him() => new((float)him.X, (float)him.Z);
        Vector2 Middle() { var s = Vector2.Zero; var n = 0; foreach (ref readonly var b in C.Battle.Bodies) if (men.Contains(b.Id) && b.Act != Act.Dead) { s += new Vector2((float)b.X, (float)b.Z); n++; } return n == 0 ? stood : s / n; }

        // Close to the soldiers, from the bugs' side.
        Do(2, () => { him = Somebody(); See(Him(), 15, 262); }); Mouse(() => new Vector2(_app.Ui.Size.X * 0.5f, _app.Ui.Size.Y * 0.8f)); Picture("soldiers.png", 25);

        // One squad by a click, several by a box.
        Do(3, () => { him = Somebody(); See(Him(), 70); }); Do(1, () => { him = Somebody(); at = Seen(Him(), him.Lift + 0.9f); }); Mouse(() => at, 1); Button(0); Do(2, () => { Check(Hand.Chosen.Count == 1 && Group(Hand.Chosen.First()).Kind == GroupKind.Squad, $"a click on a soldier chose {Hand.Chosen.Count} groups"); });
        Do(2, () => See(Him(), 95)); Drag(() => _app.Ui.Size * new Vector2(0.25f, 0.3f), () => _app.Ui.Size * new Vector2(0.75f, 0.75f)); Do(2, () => Check(Hand.Chosen.Count >= 2, $"a box over the line chose {Hand.Chosen.Count} groups")); Picture("selected.png", 20);

        // One of them attacks over the open, then falls back, holds, and goes back to the computer.
        Do(2, () => { him = Somebody(); See(Him() - new Vector2(15, 0), 80); }); Do(1, () => { him = Somebody(); at = Seen(Him(), him.Lift + 0.9f); }); Mouse(() => at, 1); Button(0); Do(2, () =>
        {
            squad = Hand.Chosen.FirstOrDefault(-1); Check(squad >= 0, "nobody is chosen to attack"); var ids = new List<int>(); foreach (ref readonly var b in C.Battle.Bodies) if (b.Act != Act.Dead && C.Battle.GroupOf(b.Id) == squad) ids.Add(b.Id); men = [.. ids]; stood = Middle(); target = stood - new Vector2(30, 0);
        });
        Mouse(() => Seen(target), 3); Button(1); Do(5, () => { var g = Group(squad); Check(g.Player && Vector2.Distance(new(g.ToX, g.ToZ), target) < 25, $"the right click sent squad {squad} to {g.ToX:F0},{g.ToZ:F0}, not {target}"); }); Picture("attack.png", 40);
        Do(420, () => { }); Do(1, () => Check(Vector2.Distance(Middle(), stood) > 5, $"told to attack, the squad moved {Vector2.Distance(Middle(), stood):F1} m in eight seconds")); Press("T"); Do(3, () => Check(Group(squad).Player, "T (fall back) didn't keep the squad in hand")); Do(2, () => _app.Hands.Key("Ctrl", true)); Press("U"); Do(2, () => _app.Hands.Key("Ctrl", false)); Do(3, () => Check(!Group(squad).Player, "Ctrl+U didn't give the squad back"));

        // Shells along a line, drawn with the hand; then they land.
        Do(2, () => { guns = Groups().First(g => g is { Side: Side.Humans, Kind: GroupKind.Howitzers }).Number; target = Crowd(75) ?? new Vector2(-170, 0); See(target, 150); }); Press("G"); Drag(() => Seen(target + new Vector2(0, -28)), () => Seen(target + new Vector2(0, 28)), () => Picture("artillery.png", 15));
        Do(3, () => { var f = C.Battle.Firing(guns); Check(f.Busy && Vector2.Distance((new Vector2(f.X, f.Z) + new Vector2(f.ToX, f.ToZ)) / 2, target) < 30, $"the line for the guns gave: busy {f.Busy}, {f.X:F0},{f.Z:F0} to {f.ToX:F0},{f.ToZ:F0}, wanted {target}; a guess says \"{C.Battle.Guess(new Order(OrderKind.Fire, guns, target.X, target.Y - 28, target.X, target.Y + 28)).Why}\""); });
        Until(1500, () => C.Battle.Firing(guns) is { Busy: true, Lands: < 0.15f }, "the guns never came to their first salvo"); Picture("salvo.png", 24); Do(1, () => Check(_app.Parts.OfType<SettingsPart>().First().Counts.Shells >= 3, "no shells were counted")); Press("Home"); Do(70, () => { });
    }

    /// <summary>The player's numbers saved, put away, brought back, and a battle begun with them.</summary>
    private void Presets()
    {
        IChanging Rules() => (IChanging)C.Live.Sim; var own = BattleData.Load(); var n = 0;
        Click("Save as..."); Mouse(() => Where("Name") + new Vector2(60, 26), 3); Button(0); for (var i = 0; i < 20; i++) Press("Backspace"); Do(3, () => _app.Hands.Type("Mine")); Press("Enter"); Click("Save"); Do(3, () => Check(Directory.GetFiles(Path.Combine(folder, "balance"), "Mine*.json", SearchOption.AllDirectories).Length == 1, "the preset wasn't saved"));
        Click("Reset all"); Click("Yes, reset all"); Do(3, () => Check(Rules().Data.Rifle.Damage == own.Rifle.Damage, "Reset all left the rifle changed")); Click("Load"); Click("Mine"); Do(5, () => Check(Rules().Data.Rifle.Damage == 54, $"the loaded preset gives the rifle {Rules().Data.Rifle.Damage}, not 54"));
        Do(1, () => n = _app.Battles); Click("Start again with these"); Do(60, () => { }); Do(1, () => Check(_app.Battles == n + 1 && C.Time < 5 && Rules().Data.Rifle.Damage == 54 && C.Setup.Bugs == 1500, $"started again: battle {_app.Battles} (was {n}), {C.Time:F1} s, rifle {Rules().Data.Rifle.Damage}, {C.Setup.Bugs} bugs"));
    }

    // ---- Ten minutes at 1x, as somebody plays.

    private readonly Stopwatch _clock = new(); private readonly Random _whim = new(4); private double _next, _lastTime, _lastClock; private readonly List<(int Battle, double At, double Battled, long Private, long Managed, float Fps)> _notes = []; private int _rounds, _fires, _ends, _slow; private readonly Dictionary<string, int> _did = [];
    public bool Long => minutes > 0;

    private void PlayOn()
    {
        if (!_clock.IsRunning) { _clock.Start(); Do(60, () => _app.Continue()); Do(1, () => { _lastTime = C.Time; _lastClock = _clock.Elapsed.TotalSeconds; }); return; }
        if (_clock.Elapsed.TotalMinutes >= minutes) { Do(1, () => { Check(_rounds > minutes * 3, $"only {_rounds} rounds were played"); Grown(); }); Press("Escape"); Click("Quit"); Do(5, () => { }); return; }
        _rounds++; void Did(string what) => _did[what] = _did.GetValueOrDefault(what) + 1; Vector2 target = default;
        if (C.Live.Sim is BattleSim { End: not BattleEnd.None } || _rounds % 14 == 0) { if (C.Live.Sim is BattleSim { End: not BattleEnd.None }) _ends++; if (C.Live.Sim is BattleSim { End: not BattleEnd.None } && _whim.Next(2) == 0) Click("Again"); else Do(2, () => C.Begin(C.Setup with { Seed = (ulong)_rounds + 20 })); Do(60, () => { }); Did("ending"); return; }
        Press("Home"); Do(75, () => { });
        switch (_whim.Next(6))
        {
            case 0 or 1: Did("attack"); Drag(() => _app.Ui.Size * new Vector2(0.3f, 0.25f), () => _app.Ui.Size * new Vector2(0.7f, 0.8f)); Mouse(() => _app.Ui.Size * new Vector2(0.35f + 0.3f * _whim.NextSingle(), 0.3f), 3); Button(1); Do(240, () => { }); if (_whim.Next(2) == 0) { Press("T"); Do(200, () => { }); Do(2, () => _app.Hands.Key("Ctrl", true)); Press("U"); Do(2, () => _app.Hands.Key("Ctrl", false)); } break;
            case 2 or 3: Did("guns"); Do(2, () => { target = Crowd(60) ?? new Vector2(-150, _whim.Next(-60, 60)); See(target, 140); }); Press("G"); Drag(() => Seen(target + new Vector2(0, -25)), () => Seen(target + new Vector2(0, 25))); Do(3, () => { if (Groups().Any(g => g is { Side: Side.Humans, Kind: not GroupKind.Squad } && C.Battle.Firing(g.Number).Busy)) _fires++; }); Press("Escape"); Do(1, () => { if (_app.Menu.Open) _app.Continue(); }); Do(500, () => { }); break;
            case 4: Did("look"); Hold("W", 50); Hold("Q", 40); Do(40, () => _app.Hands.Wheel(7)); Do(120, () => { }); Do(40, () => _app.Hands.Wheel(-12)); Hold("D", 60); Hold("E", 40); break;
            default: Did("balance"); Press("F1"); Do(30, () => { }); Mouse(() => Where("How deadly guns are (%)") + new Vector2(350 + _whim.Next(40), 4), 3); Button(0); Do(60, () => { }); Press("F1"); Press("Space"); Do(30, () => Check(C.Speed == 0, "Space didn't pause")); Press("Space"); break;
        }
    }

    private void Note()
    {
        var now = _clock.Elapsed.TotalSeconds; if (!_clock.IsRunning || now < _next) return; _next = now + 15; using var me = Process.GetCurrentProcess();
        _notes.Add((_app.Battles, now, C.Time, me.PrivateMemorySize64 >> 20, GC.GetTotalMemory(false) >> 20, _app.Fps)); var n = _notes[^1]; Console.WriteLine(FormattableString.Invariant($"{now,5:F0} s: battle {n.Battle} at {C.Time,4:F0} s, people {C.Live.Sim.Bodies.ToArray().Count(b => b.Side == Side.Humans && b.Act != Act.Dead)}, memory {n.Private} MB, of it ours {n.Managed} MB, {n.Fps:F0} fps"));
        // Not standing still: at 1x the battle's clock goes with the wall's.
        if (_notes.Count > 1 && _notes[^2] is var b && b.Battle == n.Battle && C.Time - b.Battled < 0.5 * (n.At - b.At)) { _slow++; Console.WriteLine(FormattableString.Invariant($"   only {C.Time - b.Battled:F1} s of battle in {n.At - b.At:F1} s")); }
    }

    private void Grown()
    {
        Console.WriteLine($"{_rounds} rounds: {string.Join(", ", _did.Select(d => $"{d.Key} {d.Value}"))}; the guns took {_fires} orders; {_ends} endings; {_app.Battles} battles; {_slow} slow stretches."); var early = _notes.Where(n => n.At is > 60 and < 180).Select(n => n.Private).DefaultIfEmpty().Max(); var late = _notes.Where(n => n.At > minutes * 60 - 120).Select(n => n.Private).DefaultIfEmpty().Max();
        Check(late < early + 400, $"memory grew from {early} to {late} MB"); Check(_fires > 0, "no gun ever took an order"); Check(_slow < 4, $"{_slow} times the battle hardly went on");
    }
}
