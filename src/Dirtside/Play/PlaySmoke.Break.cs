using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Play;

// The breaking test (docs/DEMO.md "The last test"): "break close|far MINUTES" begins a battle with room for far more than the game allows,
// then puts in bugs and soldiers in steps, all in view and fighting, and after each step measures the frames, the rules and the memory, one line a step.
// It stops by itself well past unplayable, when main memory passes 90%, when there is no more room, or when its minutes are up. Only for this test.
public sealed partial class PlaySmoke
{
    /// <summary>True while the breaking test runs: frames take the real time, as for a player, so the battle can fall behind.</summary>
    public bool RealTime { get; private set; }

    private const int BreakBugs = 200_000, BreakMen = 2_600, FirstBugs = 1_500; private const float Grow = 1.4f;
    private int _bPhase, _bStep, _bBattles, _bFrames, _bWorst15, _bBugKind, _bManKind; private bool _bFar, _bBehind; private double _bMinutes, _bPhaseAt, _bMeasureFrom, _bSimFrom, _bRulesFrom; private long _bTicksFrom;
    private readonly Stopwatch _bClock = new(); private double _bLastFrame; private readonly List<double> _bMs = []; private Vector2 _bFront; private string _bWhy = "";
    private readonly List<string> _bLines = []; private readonly Dictionary<string, string> _bFirst = [];

    private bool ForBreak(string[] w)
    {
        if (w[0] != "break") return false; _bFar = w[1] == "far"; _bMinutes = double.Parse(w[2], CultureInfo.InvariantCulture);
        Do(1, () => { RealTime = true; _bClock.Start(); _bPhase = 0; }); Until(50_000_000, BreakFrame, "the breaking test never ended"); Do(1, BreakSummary); return true;
    }

    private BattleSim B => (BattleSim)C.Battle;
    private double Now => _bClock.Elapsed.TotalSeconds;

    /// <summary>Before each frame. True when the test is over.</summary>
    private bool BreakFrame()
    {
        var now = Now; var frame = (now - _bLastFrame) * 1000; _bLastFrame = now;
        switch (_bPhase)
        {
            case 0: // a battle with room kept for everybody to come
                _bBattles = _app.Battles; _app.Unbounded = (BreakMen, BreakBugs); C.Begin(new PlaySetup(7, 125, 200)); _bPhase = 1; _bPhaseAt = now;
                Console.WriteLine($"BREAK {(_bFar ? "far" : "close")}, {C.Live.Quality.Name} graphics, window {_app.Window.Width}x{_app.Window.Height}, room for {BreakBugs} bugs and {BreakMen} soldiers more; {Machine()}"); return false;
            case 1: // wait for it, then look at the line
                if (_app.Battles == _bBattles || C.Battle is not BattleSim s || s.Tick < 40) { if (_app.Menu.Open) _app.Menu.Close(); return now - _bPhaseAt > 300 && Stop("the battle was never made"); }
                _app.Unbounded = null; _app.Menu.Close(); C.Speed = 1; s.ShowAll = true; _bFront = Front();
                for (var i = 0; i < s.Puttable.Count; i++) { if (s.Puttable[i].Name == "Bugs, mixed") _bBugKind = i; if (s.Puttable[i].Name == "Soldiers, mixed") _bManKind = i; }
                Console.WriteLine(FormattableString.Invariant($"  made in {now - _bPhaseAt:0.0} s; the line is at {_bFront.X:0},{_bFront.Y:0}; {s.Room(Side.Bugs)} places for bugs, {s.Room(Side.Humans)} for soldiers"));
                Console.WriteLine("  step | bugs alive | soldiers alive | on screen | frame ms (fps), worst 1%, without the wait for the screen | rules ms a tick | battle s per real s | process MB | main memory % | card MB used/of, busy %");
                _bStep = 0; Add(); return false;
            case 2: // settle
                if (now - _bPhaseAt < 3) return false; _bPhase = 3; _bMs.Clear(); _bMeasureFrom = now; _bSimFrom = C.Time; _bRulesFrom = _app.RulesMs; _bTicksFrom = _app.RulesTicks; _bFrames = 0; return false;
            case 3: // measure
                _bFrames++; if (_bFrames > 1) _bMs.Add(frame); if (now - _bMeasureFrom < 6 || _bMs.Count < 3) return false;
                return Measure(now);
            default: return true;
        }
    }

    /// <summary>Puts in bugs up to this step's number, and a soldier for every eight of them, in lots in front of and along the line.</summary>
    private void Add()
    {
        var s = B; var want = (int)(FirstBugs * MathF.Pow(Grow, _bStep)); var (bugs, men) = Living(); var lots = 0; var put = 0; var men0 = men;
        for (var left = want - bugs; left > 0 && s.Room(Side.Bugs) > 0; left -= 1000, lots++)
        {
            var spot = BugSpot(_bStep * 7 + lots); var r = s.Do(new Cheat(CheatKind.Put, _bBugKind, Math.Min(1000, left), spot.X, spot.Y)); put += Math.Min(1000, left); if (r.StartsWith("Full", StringComparison.Ordinal)) break;
        }
        var wantMen = 200 + want / 8; for (var k = 0; men < wantMen && s.Room(Side.Humans) > 0 && k < 200; k++)
        {
            var many = Math.Min(wantMen - men, 40); var z = _bFront.Y + ((k + _bStep) % 13 - 6) * (_bFar ? 22f : 6f); s.Do(new Cheat(CheatKind.Put, _bManKind, many, _bFront.X + 4, z)); men += many;
        }
        Look(); _bPhase = 2; _bPhaseAt = Now; Console.WriteLine($"  step {_bStep}: {put} bugs and {men - men0} soldiers put in ({want} bugs wanted; room left {s.Room(Side.Bugs)} bugs, {s.Room(Side.Humans)} soldiers)");
    }

    private bool Measure(double now)
    {
        var wall = now - _bMeasureFrom; var ms = _bMs.Average(); var worst = _bMs.OrderByDescending(x => x).Take(Math.Max(1, _bMs.Count / 100)).Average(); var fps = 1000 / ms; var keep = (C.Time - _bSimFrom) / wall;
        var waited = C.Watch.Usual().Where(p => p.Name == "waiting for the screen").Sum(p => p.Ms); var ticks = _app.RulesTicks - _bTicksFrom; var rules = ticks > 0 ? (_app.RulesMs - _bRulesFrom) / ticks : 0; var (bugs, men) = Living(); var seen = OnScreen();
        using var me = Process.GetCurrentProcess(); var mb = me.PrivateMemorySize64 >> 20; var load = MemoryLoad(); var card = Card();
        var line = FormattableString.Invariant($"  {_bStep,4} | {bugs,10} | {men,14} | {seen,9} | {ms,6:0.0} ({fps,5:0.0}), {worst,6:0.0}, {Math.Max(0, ms - waited),5:0.0} | {rules,6:0.0} | {keep,5:0.00} | {mb,6} | {load,3} | {card}");
        Console.WriteLine(line); _bLines.Add(line);
        void First(string what) { if (!_bFirst.ContainsKey(what)) _bFirst[what] = FormattableString.Invariant($"step {_bStep}: {seen} on screen ({bugs} bugs, {men} soldiers alive), {fps:0.0} fps, battle at {keep:0.00}x"); }
        if (fps < 60) First("below 60 fps"); if (fps < 30) First("below 30 fps"); if (fps < 15) First("below 15 fps (unplayable)"); if (keep < 0.9) { First("the battle falls behind real time"); _bBehind = true; }
        if (fps < 15) _bWorst15++;
        if (load >= 90) return Stop($"main memory at {load}%: the PC itself would be in danger");
        if (now / 60 > _bMinutes) return Stop($"its {_bMinutes} minutes are up");
        if (fps < 3 || (_bWorst15 >= 2 && _bBehind && fps < 8)) return Stop("far past unplayable");
        if (B.Room(Side.Bugs) == 0) return Stop("no more room kept for bugs");
        _bStep++; Add(); return false;
    }

    private bool Stop(string why) { _bWhy = why; _bPhase = 9; return true; }

    private void BreakSummary()
    {
        Console.WriteLine($"BREAK OVER after {Now / 60:0.0} minutes, {_bStep + 1} steps: stopped because {_bWhy}.");
        foreach (var what in (string[])["below 60 fps", "below 30 fps", "below 15 fps (unplayable)", "the battle falls behind real time"]) Console.WriteLine($"  {what}: {_bFirst.GetValueOrDefault(what, "never")}");
        RealTime = false; C.Speed = 0;
    }

    private (int Bugs, int Men) Living() { int b = 0, m = 0; foreach (ref readonly var x in C.Battle.Bodies) if (x.Act is not (Act.Dead or Act.Wounded)) { if (x.Side == Side.Bugs) b++; else m++; } return (b, m); }

    private int OnScreen()
    {
        var n = 0; var size = _app.Ui.Size; foreach (ref readonly var x in C.Battle.Bodies) if (x.Act is not Act.Dead && _app.Ui.Project!(new((float)x.X, (float)x.Z), x.Lift + 0.8f, out var p) && p.X >= 0 && p.Y >= 0 && p.X <= size.X && p.Y <= size.Y) n++; return n;
    }

    /// <summary>The middle of our soldiers at the start: where the line is.</summary>
    private Vector2 Front() { double x = 0, z = 0; var n = 0; foreach (ref readonly var b in C.Battle.Bodies) if (b.Side == Side.Humans && b.Act != Act.Dead) { x += b.X; z += b.Z; n++; } return n == 0 ? Vector2.Zero : new((float)(x / n), (float)(z / n)); }

    /// <summary>Lots of a thousand bugs in front of the line, nearest first. Far: rows 45 m apart over the whole field. Close: packed into what the close view shows, so they crowd as they come in.</summary>
    private Vector2 BugSpot(int lot)
    {
        var half = (float)B.HalfSize - 30; if (!_bFar) { var c = lot % 9; return new(_bFront.X - 35 - c / 3 * 22, _bFront.Y + (c % 3 - 1) * 24); }
        var rows = Math.Max(1, (int)((_bFront.X + half - 40) / 45)); var across = 11; var k = lot % (rows * across); var row = k / across; var col = k % across;
        return new(Math.Clamp(_bFront.X - 40 - row * 45, -half, half), Math.Clamp(_bFront.Y + ((col + 1) / 2 * ((col & 1) == 0 ? 1 : -1)) * 45, -half, half));
    }

    private void Look() { if (_bFar) See(new(_bFront.X - 120, _bFront.Y), 700); else See(new(_bFront.X - 30, _bFront.Y), 150); }

    private static int MemoryLoad() { var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() }; return GlobalMemoryStatusEx(ref m) ? (int)m.Load : -1; }
    private static string Machine() { var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() }; GlobalMemoryStatusEx(ref m); return $"{Environment.ProcessorCount} processor threads, {m.Total >> 30} GB main memory ({m.Load}% in use), card {Card()}"; }

    /// <summary>The card's memory in use and its size, and how busy it is, from the driver's own tool. Taken between measurements, never during one.</summary>
    private static string Card()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used,memory.total,utilization.gpu --format=csv,noheader,nounits") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })!;
            var text = p.StandardOutput.ReadToEnd(); if (!p.WaitForExit(4000)) { p.Kill(); return "?"; } var v = text.Trim().Split(',', StringSplitOptions.TrimEntries); return v.Length < 3 ? "?" : $"{v[0]}/{v[1]}, {v[2]}";
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return "?"; }
    }

    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus { public uint Length, Load; public ulong Total, Free, PageTotal, PageFree, VirtualTotal, VirtualFree, Extended; }
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
}
