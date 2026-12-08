using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 kills W3 (B7 4, trimmed by the brief): does-it-crash-or-break checks only, each seconds long. kills.json is whole; a Blade bug's move holds a man alive, kills him
/// on its beat and tears on its tear; a man saved inside the window lives wounded, one after it dies; nobody is taken from a vehicle, a bunker or the air, and a full table gives a
/// plain death; a knock never lands on a man in a trench, but a jaw move lifts him out; the Tunnel bug's charge kills and knocks a bunched line and crosses a trench without harming
/// it or the man in it; 600 ticks of melee allocate nothing; a war saved mid-move loads and finishes it. Nothing here is about balance. Each was seen failing once on purpose.</summary>
public class V012KillTests : IDisposable
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private delegate void StruckFn(in Fx f);
    private delegate void KillFn(int i, Vector3 push, float torn, float at, ushort cause);
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static T Call<T>(BattleSim s, string name) where T : Delegate => s.GetType().GetMethod(name, Any)!.CreateDelegate<T>(s);
    private static BattleSim Battle() => new(new BattleSetup(3, 120, 40, BattleField.Barrows(3), 2) { Gathered = true });
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "dirtside kill tests", Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    private static void Put(Body[] b, int j, float x, float z, float yaw = 0) { b[j].X = x; b[j].Z = z; b[j].VX = b[j].VZ = 0; b[j].InTrench = false; b[j].Node = -1; b[j].Within = -1; b[j].Where = 0; b[j].Yaw = b[j].AimYaw = yaw; b[j].Riding = false; b[j].Carrier = -1; }
    private static int[] Kind(Body[] b, int kind, int n) => [.. Enumerable.Range(0, b.Length).Where(j => b[j].Kind == kind && b[j].Alive && !b[j].Gone && !b[j].Riding && b[j].Carries < 0).Take(n)];
    private static int[] Men(Body[] b, int n) => [.. Enumerable.Range(0, b.Length).Where(j => b[j].Side == Side.Humans && b[j].Able && !b[j].Riding && b[j].Within < 0 && b[j].Carries < 0 && b[j].Role is Role.Rifleman or Role.Leader or Role.Engineer).Take(n)];
    /// <summary>A bug and a man a metre in front of it, both still, the man easy to kill.</summary>
    private static void Pair(Body[] b, int bug, int man, float x, float z) { Put(b, bug, x, z); Put(b, man, x, z + 1.0f, MathF.PI); b[man].Hp = 1; b[man].Down = false; b[man].Downs = 2; b[man].Act = Act.Idle; }
    private static Fx Blow(int bug, int man, float much = 1000) => new() { Kind = FxKind.Strike, A = bug, B = man, P = much, Q = 3, At = 0.4f };
    private static (BattleSim, Body[], StruckFn, KillFn) Frozen() { var s = Battle(); for (var t = 0; t < 10; t++) s.Step(); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Do(new Cheat(CheatKind.FreezeOurs, 1)); s.Step(); return (s, (Body[])Field(s, "_b"), Call<StruckFn>(s, "Struck"), Call<KillFn>(s, "Kill")); }

    /// <summary>Check 1: every move names a fighting bug, a known place and known parts; its beats come in order inside it; every fighting kind has a move for a man standing and a jaw move
    /// for a man in a trench; the Tunnel bug tears in two; fire has its move; every heavy bug knocks. Break: a tear after the move's end.</summary>
    [Fact]
    public void Kills_json_is_whole()
    {
        var d = BattleData.Load(); var k = d.Kills; var moves = k.Moves!; var names = d.Kinds.Select(x => x.Name).ToHashSet(); var bad = new List<string>();
        string[] parts = ["", "arm", "arm_l", "arm_r", "leg", "leg_l", "leg_r", "head", "halves"];
        foreach (var m in moves)
        {
            if (m.Bug.Length > 0 && (!names.Contains(m.Bug) || d.Kinds.First(x => x.Name == m.Bug).Side != "bugs")) bad.Add($"{m.Name}: no bug kind {m.Bug}");
            if (m.Victim is not ("stand" or "trench" or "lying" or "any" or "fire")) bad.Add($"{m.Name}: victim {m.Victim}");
            if (!parts.Contains(m.Tear) || !parts.Contains(m.Tear2)) bad.Add($"{m.Name}: parts {m.Tear}, {m.Tear2}");
            if (m.Needs is not ("" or "arms" or "partner")) bad.Add($"{m.Name}: needs {m.Needs}");
            if (!(m.SaveWindow >= 0 && m.SaveWindow <= m.Length && m.Length <= m.Busy && m.Length > 0)) bad.Add($"{m.Name}: window {m.SaveWindow}, length {m.Length}, busy {m.Busy}");
            if (m.Tear.Length > 0 && !(m.TearAt >= m.SaveWindow && m.TearAt <= m.Length)) bad.Add($"{m.Name}: tear at {m.TearAt}");
            if (m.Tear2.Length > 0 && !(m.Tear2At >= m.SaveWindow && m.Tear2At <= m.Length)) bad.Add($"{m.Name}: second tear at {m.Tear2At}");
            if (m.ThrowSpeed > 0 && !(m.ThrowAt >= m.SaveWindow && m.ThrowAt <= m.Length)) bad.Add($"{m.Name}: throw at {m.ThrowAt}");
            if (m.Lifts && m.Victim != "trench") bad.Add($"{m.Name}: lifts a man who isn't in a trench");
        }
        Assert.True(moves.Select(m => m.Name).Distinct().Count() == moves.Length, "a move name twice");
        foreach (var bug in (string[])["bug_hurrier", "bug_shoveller", "bug_bier", "bug_beadle", "bug_censer", "bug_taper", "bug_mason", "bug_biter", "bug_guard"])
        {
            if (!moves.Any(m => m.Bug == bug && m.Victim is "stand" or "any")) bad.Add($"{bug}: no move for a man standing");
            if (!moves.Any(m => m.Bug == bug && m.Victim == "trench" && m.Lifts)) bad.Add($"{bug}: no jaw move for a man in a trench");
        }
        if (!moves.Any(m => m.Bug == "bug_bier" && (m.Tear == "halves" || m.Tear2 == "halves"))) bad.Add("the Tunnel bug doesn't tear in two");
        if (!moves.Any(m => m.Victim == "fire")) bad.Add("no move for a death by fire");
        foreach (var heavy in (string[])["bug_shoveller", "bug_bier", "bug_beadle", "bug_mason", "bug_guard"]) if (!(k.Knock?.By ?? []).Any(x => x.Name == heavy && x.Share > 0)) bad.Add($"{heavy} doesn't knock");
        Assert.NotNull(k.Charge); Assert.True(k.Most > 0 && k.Ring > 0);
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>Check 2: a Blade bug's blow takes a standing man: held alive and down until the kill beat, dead on it, his arm off on the tear with one PartOff, then thrown; the bug is
    /// busy and then free. A second man is saved when his bug is killed inside the window (alive, down, free, medics may take him); a third dies when his bug is killed after it.
    /// Break: the kill beat skipped.</summary>
    [Fact]
    public void A_blade_move_kills_on_its_beat_and_a_man_saved_in_the_window_lives()
    {
        var (s, b, struck, kill) = Frozen(); using var _ = s; var bugs = Kind(b, BattleSim.Hurrier, 3); var men = Men(b, 3); Assert.Equal(3, bugs.Length); Assert.Equal(3, men.Length);
        var x = b[bugs[0]].X; var z = b[bugs[0]].Z;
        for (var p = 0; p < 3; p++) { Pair(b, bugs[p], men[p], x + p * 12, z); }
        s.Step(); for (var p = 0; p < 3; p++) struck(Blow(bugs[p], men[p]));
        for (var p = 0; p < 3; p++) { Assert.Equal(bugs[p] + 1, b[men[p]].Killer); Assert.NotEqual(Act.Dead, b[men[p]].Act); Assert.True(b[men[p]].Down, "held but not down"); Assert.NotEqual(0, b[bugs[p]].Move); }
        Assert.Equal(3, s.KillsNow); var mv = s.Data.Kills.Moves![b[men[0]].Move - 1]; var tears = (mv.Tear.Length > 0 ? 1 : 0) + (mv.Tear2.Length > 0 ? 1 : 0);
        var id = b[men[0]].Id; var partOffs = 0; var killedAt = -1; var bugDead = false; var lateDead = false;
        for (var t = 1; t <= (int)(MathF.Max(mv.Busy, mv.Length) * 20) + 4; t++)
        {
            if (t == 4) kill(bugs[1], default, 0, 0, 0); // inside the window
            if (!lateDead && b[men[2]].Act == Act.Dead) { lateDead = true; kill(bugs[2], default, 0, 0, 0); bugDead = true; } // after the beat
            s.Step(); foreach (var h in s.Happenings) if (h.Kind == HappeningKind.PartOff && h.Body == id) partOffs++;
            if (killedAt < 0 && b[men[0]].Act == Act.Dead) killedAt = t;
            Assert.True(b[men[0]].Act == Act.Dead || t * 0.05f < mv.SaveWindow + 0.051f, $"still alive at {t * 0.05f:0.00} s");
        }
        Assert.InRange(killedAt * 0.05f, mv.SaveWindow - 0.06f, mv.SaveWindow + 0.06f); Assert.Equal(tears, partOffs); Assert.True(tears == 0 || b[men[0]].PartsLost != 0, "no part off");
        Assert.Equal(0, b[bugs[0]].Move); Assert.Equal(0, b[men[0]].Killer); Assert.Equal(0, s.KillsNow);
        Assert.NotEqual(Act.Dead, b[men[1]].Act); Assert.True(b[men[1]].Down); Assert.Equal(0, b[men[1]].Killer); Assert.Equal(0, b[men[1]].Move); Assert.Equal(1, s.MenSaved);
        Assert.True(bugDead); Assert.Equal(Act.Dead, b[men[2]].Act); Assert.Equal(0, b[men[2]].Killer);
    }

    /// <summary>Check 2b (review): late in a war (past 30 s), a bug that begins a move still holds it on its own ticks (bugs not frozen): its Move stays and it stays where it is.
    /// Break: Busy without the move's start (MoveAt), as first written.</summary>
    [Fact]
    public void A_bug_late_in_a_war_holds_its_move()
    {
        using var s = Battle(); for (var t = 0; t < 10; t++) s.Step(); s.Do(new Cheat(CheatKind.FreezeOurs, 1)); s.Step(); var b = (Body[])Field(s, "_b");
        typeof(BattleSim).GetField("_tick", Any)!.SetValue(s, 5000); var struck = Call<StruckFn>(s, "Struck");
        var bug = Kind(b, BattleSim.Hurrier, 1)[0]; var man = Men(b, 1)[0]; var x = b[bug].X; var z = b[bug].Z; Pair(b, bug, man, x, z); b[bug].Cool = 0; struck(Blow(bug, man));
        Assert.Equal(bug + 1, b[man].Killer); var mv = b[bug].Move; Assert.NotEqual(0, mv);
        for (var t = 0; t < 4; t++) s.Step();
        Assert.Equal(mv, b[bug].Move); Assert.True(MathF.Abs(b[bug].X - x) + MathF.Abs(b[bug].Z - z) < 0.3f, "the bug walked off in its move");
    }

    /// <summary>Check 3: nobody is taken from a vehicle, a bunker or the air: each dies a plain death. With room for one move, the second kill is plain and counted. Break: Takeable true.</summary>
    [Fact]
    public void Nobody_is_taken_from_vehicles_bunkers_or_the_air_and_a_full_table_gives_a_plain_death()
    {
        var (s, b, struck, _) = Frozen(); using var _s = s; var bugs = Kind(b, BattleSim.Hurrier, 5); var men = Men(b, 5); var x = b[bugs[0]].X; var z = b[bugs[0]].Z;
        for (var p = 0; p < 5; p++) Pair(b, bugs[p], men[p], x + p * 12, z);
        b[men[0]].Riding = true; b[men[0]].Carrier = bugs[4]; b[men[1]].Where = 3; b[men[2]].Air = 2; s.Data.Kills = s.Data.Kills with { Most = 1 }; s.Step();
        for (var p = 0; p < 3; p++) { struck(Blow(bugs[p], men[p])); Assert.Equal(Act.Dead, b[men[p]].Act); Assert.Equal(0, b[men[p]].Killer); Assert.Equal(0, b[men[p]].Move); }
        struck(Blow(bugs[3], men[3])); Assert.Equal(bugs[3] + 1, b[men[3]].Killer); Put(b, men[4], b[bugs[4]].X, b[bugs[4]].Z + 1); b[men[4]].Hp = 1; b[men[4]].Downs = 2;
        struck(Blow(bugs[4], men[4])); Assert.Equal(Act.Dead, b[men[4]].Act); Assert.Equal(0, b[men[4]].Killer); Assert.Equal(1, s.KillsLost);
        for (var t = 0; t < 60; t++) s.Step();
    }

    /// <summary>Check 4: a Shield bug's blow that doesn't kill never knocks a man in a trench (and the NoStun cheat stops it in the open); in the open it throws him, he lands, lies
    /// knock.lie and gets up (knock.getUp s held, humans W5); a killing blow on a man in a trench is a jaw move that lifts him out. Break: the trench test taken out of Knock.</summary>
    [Fact]
    public void A_knock_never_lands_on_a_man_in_a_trench_but_a_jaw_move_lifts_him_out()
    {
        var (s, b, struck, _) = Frozen(); using var _s = s; var bugs = Kind(b, BattleSim.Shoveller, 2); var men = Men(b, 2); Assert.Equal(2, bugs.Length);
        var d = s.Data; d.Kills = d.Kills with { Knock = d.Kills.Knock! with { By = [.. d.Kills.Knock!.By!.Select(k => k with { Share = 1 })] } };
        var x = b[bugs[0]].X; var z = b[bugs[0]].Z; Pair(b, bugs[0], men[0], x, z); Pair(b, bugs[1], men[1], x + 15, z); foreach (var m in men) { b[m].Hp = b[m].Full; b[m].Downs = 0; }
        b[men[0]].InTrench = true; s.Step();
        struck(Blow(bugs[0], men[0], 1)); Assert.Equal(0f, b[men[0]].Air); Assert.Equal(0, b[men[0]].KnockUntil); Assert.Equal(0, s.MenKnocked);
        s.Do(new Cheat(CheatKind.NoStun, 1)); s.Step(); struck(Blow(bugs[1], men[1], 1)); Assert.Equal(0, s.MenKnocked); s.Do(new Cheat(CheatKind.NoStun, 0)); s.Step();
        struck(Blow(bugs[1], men[1], 1)); Assert.Equal(1, s.MenKnocked); Assert.True(b[men[1]].Air > 0, "not thrown"); Assert.True(b[men[1]].Move >= s.KnockBase);
        // v0.1.2 (humans W5): after lying he stands up for knock.getUp s (Move 0, still held, not moving), then he is free.
        var lie = (int)((d.Kills.Knock!.Lie + d.Kills.Knock!.GetUp) * 20); var up = false; var rising = false;
        for (var t = 0; t < 120 + lie && !up; t++) { s.Step(); rising |= b[men[1]].Move == 0 && b[men[1]].KnockUntil > s.Tick && b[men[1]].VX == 0 && b[men[1]].VZ == 0; up = b[men[1]].Move == 0 && b[men[1]].KnockUntil == 0 && b[men[1]].Air == 0; }
        Assert.True(rising, "he never stood up slowly (knock.getUp)"); Assert.True(up, "he never got up"); Assert.NotEqual(Act.Dead, b[men[1]].Act);
        b[men[0]].Hp = 1; b[men[0]].Downs = 2; s.Step(); struck(Blow(bugs[0], men[0])); Assert.Equal(bugs[0] + 1, b[men[0]].Killer); Assert.False(b[men[0]].InTrench, "the jaw move left him in the trench");
        Assert.True(d.Kills.Moves![b[men[0]].Move - 1].Lifts);
        for (var t = 0; t < 80; t++) s.Step(); Assert.Equal(Act.Dead, b[men[0]].Act);
    }

    /// <summary>Check 5: a Tunnel bug with men bunched in the open ahead charges in a straight line: every man in its path is dead or was knocked, the man in a trench on its way is
    /// untouched, and the ground (trench included) is the same after it. Break: the charge never starts.</summary>
    [Fact]
    public void The_charge_kills_and_knocks_a_bunched_line_and_crosses_a_trench_unharmed()
    {
        using var s = Battle(); for (var t = 0; t < 10; t++) s.Step(); s.Do(new Cheat(CheatKind.FreezeOurs, 1)); var b = (Body[])Field(s, "_b"); var feet = (Footing)Field(s, "_g");
        var bier = Kind(b, BattleSim.BierKind, 1); Assert.True(bier.Length == 1, "no Tunnel bug in the battle"); var t0 = bier[0];
        for (var j = 0; j < b.Length; j++) if (b[j].Side == Side.Bugs && j != t0) { b[j].Gone = true; b[j].Under = 0; }
        var men = Men(b, 6); Assert.Equal(6, men.Length); var bx = b[t0].X; var k0 = Enumerable.Range(0, feet.Nodes).OrderBy(k => MathF.Abs(feet.Node[k].X - bx)).First(k => !feet.Stuck(feet.Node[k].X, feet.Node[k].Y - 7) && !feet.Stuck(feet.Node[k].X, feet.Node[k].Y + 12));
        float x = feet.Node[k0].X, z = feet.Node[k0].Y - 7; Put(b, t0, x, z, 0); b[t0].Hp = b[t0].Full * 50; b[t0].Full *= 50; var tx = x; var tz = z + 7;
        for (var p = 0; p < 5; p++) { Put(b, men[p], x + (p % 2 - 0.5f) * 0.8f, tz + 3 + p * 2.2f, MathF.PI); b[men[p]].Hp = b[men[p]].Full; b[men[p]].Downs = 0; }
        var dug = men[5]; Put(b, dug, tx, tz, MathF.PI); b[dug].InTrench = true; b[dug].Node = k0; var hp = b[dug].Hp = b[dug].Full;
        var cut = feet.Cut(tx, tz); var at = feet.NodeOn(tx, tz); var hit = new bool[5]; var charged = false; var crossed = false;
        for (var t = 0; t < 240; t++)
        {
            s.Step(); charged |= b[t0].Act == Act.Charge; crossed |= charged && b[t0].Z > tz + 3; for (var p = 0; p < 5; p++) hit[p] |= b[men[p]].Act == Act.Dead || b[men[p]].Air > 0 || b[men[p]].KnockUntil != 0;
            b[dug].X = tx; b[dug].Z = tz; b[dug].InTrench = true; b[dug].Node = k0; // he stays in his trench
        }
        Assert.True(charged, "it never charged"); Assert.True(hit.All(h => h), $"men missed: {string.Join(", ", hit)}");
        Assert.Equal(hp, b[dug].Hp); Assert.Equal(0, b[dug].KnockUntil); Assert.True(crossed, "it didn't cross the trench"); Assert.Equal(at, feet.NodeOn(tx, tz)); Assert.Equal(cut, feet.Cut(tx, tz), 2);
    }

    /// <summary>Check 6: 600 ticks of melee with moves always running allocate nothing on the step's thread; and a war saved mid-move loads and finishes it (the man dies on the beat,
    /// the bug is free). Break: a list made in Kills.</summary>
    [Fact]
    public void Melee_allocates_nothing_and_a_move_survives_save_and_load()
    {
        var (s, b, struck, _) = Frozen(); using (s)
        {
            var bugs = Kind(b, BattleSim.Hurrier, 20); var men = Men(b, 20); var n = Math.Min(bugs.Length, men.Length); Assert.True(n >= 8); var x = b[bugs[0]].X; var z = b[bugs[0]].Z;
            void Again(int p) { Pair(b, bugs[p], men[p], x + p % 5 * 10, z + p / 5 * 10); b[men[p]].PartsLost = 0; b[men[p]].Move = 0; b[men[p]].Killer = 0; b[men[p]].KnockUntil = 0; b[men[p]].Air = 0; b[men[p]].VY = 0; }
            for (var p = 0; p < n; p++) Again(p); s.Step();
            void Tick() { for (var p = 0; p < n; p++) if (b[bugs[p]].Move == 0 && b[men[p]].Killer == 0) { if (b[men[p]].Act == Act.Dead || b[men[p]].Air > 0) Again(p); else struck(Blow(bugs[p], men[p])); } s.Step(); }
            for (var t = 0; t < 100; t++) Tick();
            var before = GC.GetAllocatedBytesForCurrentThread(); var most = 0; for (var t = 0; t < 600; t++) { Tick(); most = Math.Max(most, s.KillsNow); } var used = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.True(most >= n / 2, $"only {most} moves at once of {n}: " + string.Join("; ", Enumerable.Range(0, n).Select(p => $"{b[bugs[p]].Move} {b[men[p]].Killer} {b[men[p]].Act} {b[men[p]].Air:0.0} {b[men[p]].Down} {b[bugs[p]].Act} {b[bugs[p]].Down}"))); Assert.Equal(0, used);
        }
        using var w = BattleSim.NewWar(9, new WarSetup(Half: 800, Apart: 1200, Squads: 3, Bugs: 100), BattleNumbers.Own(0, 0).Make(new Dictionary<string, float>()), 2); for (var t = 0; t < 5; t++) w.Step();
        w.Do(new Cheat(CheatKind.FreezeBugs, 1)); w.Do(new Cheat(CheatKind.FreezeOurs, 1)); w.Step(); var wb = (Body[])Field(w, "_b");
        var bug = Enumerable.Range(0, wb.Length).First(j => wb[j].Kind == BattleSim.Hurrier && wb[j].Side == Side.Bugs && !wb[j].Riding); var man = Men(wb, 1)[0]; var mx = wb[man].X; var mz = wb[man].Z;
        wb[bug].Gone = false; wb[bug].Act = Act.Idle; wb[bug].Hp = wb[bug].Full; Pair(wb, bug, man, mx, mz - 1); w.Step(); Call<StruckFn>(w, "Struck")(Blow(bug, man)); Assert.Equal(bug + 1, wb[man].Killer); w.Step();
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, "move.war"); WarSave.Take(w, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
        using var l = WarSave.Load(file, 2); var lb = (Body[])Field(l, "_b"); Assert.Equal(1, l.KillsNow); Assert.Equal(bug + 1, lb[man].Killer); Assert.Equal(wb[man].Move, lb[man].Move);
        for (var t = 0; t < 80; t++) l.Step();
        Assert.Equal(Act.Dead, lb[man].Act); Assert.Equal(0, lb[bug].Move); Assert.Equal(0, l.KillsNow);
    }
}
