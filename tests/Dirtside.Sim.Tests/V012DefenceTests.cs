using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;
using BodyTask = Dirtside.Sim.Battle.Task;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2, track defences (wave 3): does-it-crash-or-break checks only; how it plays is the owner's to see. Each was seen failing once (docs/reports/v012-defences.md).</summary>
public class V012DefenceTests
{
    private static readonly WarSetup Small = new(Half: 1500, Apart: 1200, Squads: 2, Bugs: 400);
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static object? Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o);
    private static void SetField(object o, string name, object v) => o.GetType().GetField(name, Any)!.SetValue(o, v);
    private static MethodInfo Method(object o, string name, int args) => o.GetType().GetMethods(Any).Single(m => m.Name == name && m.GetParameters().Length == args);
    private static object? Call(object o, string name, params object?[] args) => Method(o, name, args.Length).Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b")!;
    private static Household[] Houses(BattleSim s) => (Household[])Field(s, "_houses")!;
    private static Squad[] Squads(BattleSim s) => (Squad[])Field(s, "_squads")!;
    private static WarState War(BattleSim s) => (WarState)Field(s, "_w")!;
    private static DefenceBook Book(BattleSim s) => (DefenceBook)Field(s, "_def")!;
    private static void Steps(BattleSim s, int n) { for (var t = 0; t < n; t++) s.Step(); }

    /// <summary>A spot on the ground at least <paramref name="clear"/> metres from every squad and building of ours, well inside the map.</summary>
    private static (float X, float Z) Away(BattleSim s, float clear, float from = 450)
    {
        var w = War(s); var half = w.Setup.Half - 150;
        for (var r = from; r < 1300; r += 50) for (var a = 0; a < 24; a++)
        {
            float x = w.Ship.X + r * MathF.Cos(a * MathF.Tau / 24), z = w.Ship.Z + r * MathF.Sin(a * MathF.Tau / 24); if (MathF.Abs(x) > half || MathF.Abs(z) > half) continue;
            if (Squads(s).Any(q => q.Able > 0 && (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z) < clear * clear)) continue;
            if (w.Buildings.Any(b => !b.Ruin && (b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z) < clear * clear)) continue; return (x, z);
        }
        throw new Exception("no clear spot");
    }

    /// <summary>A building of ours, finished, at x, z facing yaw; a line (wire, traps, trench, bank) of that length through it.</summary>
    private static Structure Build(BattleSim s, string kind, float x, float z, float yaw, float length = 0)
    {
        var k = (int)Call(s, "BuildingKind", kind)!; var b = (Structure)Call(s, "Place", k, x, z, yaw, length > 0 ? 0f : 1f)!; if (length <= 0) return b;
        b.Long = length; Call(s, "Pieces", b); b.Built = 1; Call(s, "Lay", b); return b;
    }

    /// <summary>One bug put down by the cheat (Puts: 0 Blade, 1 Shield, 4 Glue, 5 Basket, 14 Biter), its body's place.</summary>
    private static int Put(BattleSim s, int what, float x, float z, int many = 1)
    {
        var before = Bodies(s).Select((b, i) => (b, i)).Where(t => t.b.Side == Side.Bugs && t.b.Able).Select(t => t.i).ToHashSet(); s.Do(new Cheat(CheatKind.Put, what, many, x, z));
        return Enumerable.Range(0, Bodies(s).Length).First(i => Bodies(s)[i].Side == Side.Bugs && Bodies(s)[i].Able && !before.Contains(i));
    }

    /// <summary>B10 checks 2, 3, 11 (the owner: night cuts our soldiers' sight; light gives the reach back; a shining pool is an eye that spots for the guns; resin blinds it until Engineers
    /// wipe it). At full night a man doesn't pick out an unlit bug 100 m off, by day he does; in a shining pool he does; the pool is watched with no squad near; blinded or by day it is not.</summary>
    [Fact]
    public void NightCutsSightAndASpotlightPoolGivesItBack()
    {
        using var s = BattleSim.NewWar(5, Small, With(("planet.look.day.start", 0f))); Steps(s, 12); var sight = s.Data.Kinds[3].Sight;
        Assert.InRange((float)Field(s, "_dark")!, 0.99f, 1.01f); Assert.InRange((float)Field(s, "_sightNow")!, s.Data.Night.Sight - 0.01f, s.Data.Night.Sight + 0.01f);
        var (px, pz) = Away(s, 300); Assert.False((bool)Call(s, "NightSees", 100f, sight, px, pz)!, "at full night an unlit bug 100 m off was seen");
        // A spotlight 150 m off the spot, its front towards it, pointed at it.
        var lx = px - 150f; var light = Build(s, "spotlight", lx, pz, MathF.PI / 2); Steps(s, 2); s.Give(new Order(OrderKind.Point, light.Number, px, pz)); Steps(s, 40); var bk = Book(s); var k = light.Slot;
        Assert.True(bk.Shines[k], "the spotlight doesn't shine at night"); float qx = bk.PoolX[k], qz = bk.PoolZ[k]; Assert.True(MathF.Abs(qz - pz) < 30, $"the pool is not where it was pointed ({qx:F0},{qz:F0})");
        Assert.True((bool)Call(s, "NightSees", 100f, sight, qx, qz)!, "in the pool a bug 100 m off was not seen");
        Assert.DoesNotContain(Squads(s), q => q.Able > 0 && (q.X - qx) * (q.X - qx) + (q.Z - qz) * (q.Z - qz) < 200 * 200);
        Assert.True((bool)Call(s, "Watched", qx, qz)!, "a shining pool with no squad near is not watched");
        Call(s, "BlindLights", lx, pz); Steps(s, 12); Assert.True(bk.Blinded[k]); Assert.False(bk.Shines[k]); Assert.False((bool)Call(s, "Watched", qx, qz)!, "a blinded spotlight still spots");
        Assert.True((bool)Call(s, "Wants", light)!, "a blinded spotlight wants no Engineers"); Call(s, "WipeLight", light, 100f); Steps(s, 12); Assert.False(bk.Blinded[k]); Assert.True(bk.Shines[k], "wiped, it doesn't shine again");
        s.Data.Look = s.Data.Look with { Day = s.Data.Look.Day! with { Start = 0.5f } }; Steps(s, 12); // noon
        Assert.True((float)Field(s, "_dark")! < 0.01f); Assert.True((bool)Call(s, "NightSees", 100f, sight, px, pz)!, "by day a bug 100 m off was not seen"); Assert.False(bk.Shines[k], "it shines by day"); Assert.False((bool)Call(s, "Watched", qx, qz)!, "by day the dark pool spots");
    }

    /// <summary>The owner: bugs see the same at night everywhere, except the ranged bugs (Glue, Flame), whose sight is longer at night (night.rangedSight).</summary>
    [Fact]
    public void AGlueBugSeesFurtherAtNight()
    {
        using var s = BattleSim.NewWar(5, Small, With(("planet.look.day.start", 0f))); Steps(s, 12); Call(s, "NestSpread"); var eyes = s.Data.Hive.Eyes; var eyeR = (float[])Field(s, "_eyeR")!; var ranged = (bool[])Field(s, "_eyeRanged")!;
        var h = Houses(s).First(x => x.I < ranged.Length && ranged[x.I] && eyeR[x.I] > 0); float found = 0;
        for (var a = 0; a < 32 && found == 0; a++)
        {
            float d = eyes * 1.2f + eyeR[h.I], x = h.X + d * MathF.Cos(a * MathF.Tau / 32), z = h.Z + d * MathF.Sin(a * MathF.Tau / 32); if ((int)Call(s, "SeerOf", x, z, 0f)! != h.I) continue;
            SetField(s, "_dark", 0f); var day = (int)Call(s, "SeerOf", x, z, 0f)!; SetField(s, "_dark", 1f); if (day >= 0) continue; found = 1;
        }
        Assert.True(found > 0, "no place a Glue bug's nest sees at night and not by day");
        Assert.True(s.Data.Kinds[6].Sight * s.Data.Night.RangedSight <= (float)Call(s, "BugSight", Bodies(s).First(b => b.Role == Role.Censer && b.Able))!, "a Glue bug's own sight isn't longer at night");
        Assert.Equal(s.Data.Kinds[0].Sight, (float)Call(s, "BugSight", Bodies(s).First(b => b.Role == Role.Swarm && b.Able))!); // a Blade bug sees the same
    }

    /// <summary>B10 checks 4, 5, 9, 10: wire slows and hurts a small bug and a big one crushes it; traps slow big bodies only; a Biter cuts a gap; a bug about to walk into wire turns along it
    /// unless its Psybug chose to go through.</summary>
    [Fact]
    public void WireAndTrapsSlowHurtAndBreak()
    {
        using var s = BattleSim.NewWar(5, Small); Steps(s, 12); var (x, z) = Away(s, 250); var wire = Build(s, "barbed_wire", x, z, 0, 60); var traps = Build(s, "tank_traps", x + 30, z, 0, 60); Steps(s, 12);
        var bk = Book(s); Assert.True(bk.Count[wire.Slot] > 10 && bk.Count[traps.Slot] > 10, "no pieces"); Assert.All(Enumerable.Range(bk.First[wire.Slot], bk.Count[wire.Slot]), p => Assert.Equal(DefenceBook.Whole, bk.State[p]));
        var slow = Method(s, "DefenceSlow", 1); var fxs = (FxList[])Field(s, "_bodyFx")!; var b = Bodies(s);
        var blade = Put(s, 0, x - 20, z); b[blade].X = x; b[blade].Z = z; var hp = b[blade].Hp; Assert.Equal(s.Data.Wire.Slow, (float)slow.Invoke(s, [blade])!, 3); Assert.True(b[blade].Hp < hp, "wire doesn't hurt a small bug");
        var shield = Put(s, 1, x - 20, z + 6); b[shield].X = x; b[shield].Z = z + 6; fxs[shield / 64].N = 0; Assert.Equal(1f, (float)slow.Invoke(s, [shield])!); Assert.Contains(fxs[shield / 64].A.Take(fxs[shield / 64].N), f => f.Kind == FxKind.Wall && f.W > 0);
        var piece = fxs[shield / 64].A.Take(fxs[shield / 64].N).First(f => f.Kind == FxKind.Wall).W - 1; var was = bk.Hp[piece]; Call(s, "Carry", fxs[shield / 64]); Assert.True(bk.Hp[piece] < was, "a big bug's crossing doesn't crush the wire");
        b[shield].X = x + 30; b[shield].Z = z; Assert.Equal(s.Data.Traps.Slow, (float)slow.Invoke(s, [shield])!, 3); b[blade].X = x + 30; b[blade].Z = z + 3; Assert.Equal(1f, (float)slow.Invoke(s, [blade])!);
        // A bug walking at the wire turns along it; through, it walks in.
        var h = Houses(s)[b[blade].Group]; b[blade].X = x - 3; b[blade].Z = z; var args = new object?[] { b[blade], h, 1f, 0f, null, null };
        Assert.True((bool)Method(s, "WireTurn", 6).Invoke(s, args)!, "a small bug walks into wire"); Assert.True(MathF.Abs((float)args[5]!) > MathF.Abs((float)args[4]!), "it didn't turn along the wire");
        ((byte[])Field(s, "_wireChoice")!)[h.I] = 2; ((int[])Field(s, "_wireFrom")!)[h.I] = 0; args = [b[blade], h, 1f, 0f, null, null]; Assert.False((bool)Method(s, "WireTurn", 6).Invoke(s, args)!, "told through, it still turns");
        // Biters cut a gap.
        var biter = Put(s, 14, x - 6, z + 20, 3); var bh = Houses(s)[b[biter].Group]; bh.Awake = true; for (var i = bh.First; i < bh.First + bh.Used; i++) { b[i].X = x - 0.5f + (i - bh.First) * 0.3f; b[i].Z = z + 20 + (i - bh.First) * 2; }
        Assert.Equal(Role.Biter, b[biter].Role); Assert.Equal(15, (int)b[biter].Kind);
        for (var t = 0; t < 20 * 40 && !Enumerable.Range(bk.First[wire.Slot], bk.Count[wire.Slot]).Any(p => bk.State[p] == DefenceBook.Cut); t++) { bh.Awake = true; s.Step(); }
        Assert.Contains(Enumerable.Range(bk.First[wire.Slot], bk.Count[wire.Slot]), p => bk.State[p] == DefenceBook.Cut);
    }

    /// <summary>B10 checks 6 and q36: every defence kind has health and reaches ruin under strikes (wire and traps piece by piece); a Shield bug fills a stretch of trench, and a filled
    /// line is an outline to dig again.</summary>
    [Fact]
    public void EveryDefenceBreaksAndAShieldBugFillsATrench()
    {
        using var s = BattleSim.NewWar(5, Small); Steps(s, 12); var (x, z) = Away(s, 250); var bug = Put(s, 1, x, z - 60); var b = Bodies(s); var bk = Book(s);
        var fx = new FxList(); void Strike(Structure t) { for (var n = 0; n < 400 && !t.Ruin; n++) { fx.N = 0; ref var f = ref fx.Add(FxKind.Wall, bug); f.P = t.Slot; f.Q = 400; f.Y = 10; f.X = t.X; f.Z = t.Z; Call(s, "Carry", fx); } }
        foreach (var kind in new[] { "spotlight", "bunker", "howitzer_pit" }) { var t = Build(s, kind, x + 40, z + 40 * Array.IndexOf(new[] { "spotlight", "bunker", "howitzer_pit" }, kind), 0); Assert.True(s.Data.Buildings[t.Kind].Health > 1); Strike(t); Assert.True(t.Ruin, $"{kind} never fell"); }
        foreach (var kind in new[] { "barbed_wire", "tank_traps" })
        {
            var t = Build(s, kind, x - 60, z + (kind == "barbed_wire" ? 0 : 30), 0, 40); Steps(s, 12); Assert.True(bk.Count[t.Slot] > 0);
            for (var n = 0; n < 400 && !t.Ruin; n++) for (var p = bk.First[t.Slot]; p < bk.First[t.Slot] + bk.Count[t.Slot]; p++) { fx.N = 0; ref var f = ref fx.Add(FxKind.Wall, bug); f.W = (ushort)(p + 1); f.V = 1; f.Q = 400; f.Y = 10; Call(s, "Carry", fx); }
            Assert.True(t.Ruin, $"{kind} never fell"); Assert.True(t.Hp <= 0.01f);
        }
        foreach (var kind in new[] { "trench_line", "bank" })
        {
            var t = Build(s, kind, x, z + (kind == "trench_line" ? 80 : 120), 0, 30); Steps(s, 45); Assert.NotEqual(0UL, t.Dug);
            // The Shield bug of a led nest stands at the line with its nest attacking: its own thinking fills it (GnawsLine), deed by deed.
            var h = Houses(s)[b[bug].Group]; h.Awake = true; h.Beadles = 1; var task = ((BodyTask[])Field(s, "_task")!)[bug]; task.Duty = Duty.Attack; b[bug].X = t.X; b[bug].Z = t.Z - 1.5f; b[bug].Yaw = 0; b[bug].Threat = -1; var first = t.Dug;
            for (var n = 0; n < 200 && t.Dug == first; n++) { fx.N = 0; var body = b[bug]; body.Cool = 0; var args = new object?[] { bug, body, h, task, s.Data.Kinds[b[bug].Kind], fx }; Assert.True((bool)Method(s, "GnawsLine", 6).Invoke(s, args)!, "the Shield bug doesn't work at our line"); Call(s, "Carry", fx); }
            Assert.NotEqual(first, t.Dug); Assert.True(t.Built < 1, "a filled line still counts as built"); Assert.True((bool)Call(s, "Wants", t)!, "a filled stretch wants no digging");
            for (var st = 0; st < 64; st++) for (var n = 0; n < 40; n++) Call(s, "FillWork", t.Slot, st, 1f, bug); Assert.Equal(0UL, t.Dug); Assert.Equal(0f, t.Built);
        }
    }

    /// <summary>The 3-hour run, issues 3 and 4: fast time keeps running with an awake bug 300 m off that nobody sees, and stops for one that is seen; a nest with only carriers left shows its sign
    /// where its carriers are, only while they are seen, and is forgotten when we look there and nobody is.</summary>
    [Fact]
    public void FastTimeStopsOnlyForBugsSeenAndSignsAreNeverFrozen()
    {
        using var s = BattleSim.NewWar(5, Small, With(("planet.look.day.start", 0.5f))); Steps(s, 12); var w = War(s); var b = Bodies(s); var (x, z) = Away(s, 300, 500);
        var far = Put(s, 0, x, z, 4); var h = Houses(s)[b[far].Group]; h.Awake = true; Steps(s, 2); Assert.False((bool)Call(s, "BugSeenNow")!, "an unseen bug 300 m off stops fast time");
        var q = Squads(s).First(q => q.Able > 0 && q.Trade == Trade.Soldiers); for (var i = h.First; i < h.First + h.Used; i++) { b[i].X = q.X + 6; b[i].Z = q.Z + (i - h.First); }
        for (var t = 0; t < 12 && !(bool)Call(s, "BugSeenNow")!; t++) { h.Awake = true; s.Step(); } Assert.True((bool)Call(s, "BugSeenNow")!, "a bug beside our squad doesn't stop fast time");
        // Carriers only (a nest whose fighters died): seen near our squad, then gone off where nobody looks.
        for (var i = h.First; i < h.First + h.Used; i++) { b[i].Act = Act.Dead; b[i].Hp = 0; b[i].Gone = true; } // the fighters are dead
        var p = Put(s, 5, q.X + 8, q.Z - 8, 3); var c = Houses(s)[b[p].Group]; for (var t = 0; t < 12; t++) { c.Awake = true; s.Step(); } Assert.Equal(0, c.Fighters); var sign = w.Sight.Bugs[c.I];
        Assert.True(sign.Now && sign.Able == 3, $"the carriers' sign: {sign}"); Assert.True(MathF.Abs(sign.X - (q.X + 8)) < 25, "the sign is not where the carriers are");
        var (fx, fz) = Away(s, 520, 600); x = fx; z = fz; /* beyond our fog's reach for bugs (sight.bugs) */ for (var i = c.First; i < c.First + c.Used; i++) { b[i].X = x; b[i].Z = z; b[i].VX = b[i].VZ = 0; } for (var t = 0; t < 12; t++) { c.Awake = true; s.Step(); } sign = w.Sight.Bugs[c.I]; Assert.False(sign.Now, "a sign shows carriers nobody sees");
        Assert.True(MathF.Abs(c.X - x) < 60 && MathF.Abs(c.Z - z) < 60, "the nest's middle is frozen where it was"); Assert.True(sign.Able == 0 || !w.Sight.Watched(sign.X, sign.Z), "a sign stays where we look and nobody is");
    }

    /// <summary>No allocation each tick in the night, the lights, the wire (bodies' slowing) and what the picture asks.</summary>
    [Fact]
    public void TheDefencesAllocateNothingEachTick()
    {
        using var s = BattleSim.NewWar(5, Small, With(("planet.look.day.start", 0f))); Steps(s, 12); var (x, z) = Away(s, 250); Build(s, "barbed_wire", x, z, 0, 80); Build(s, "tank_traps", x + 20, z, 0, 80); var light = Build(s, "spotlight", x - 60, z, MathF.PI / 2); Steps(s, 24);
        var blade = Put(s, 0, x, z); var step = (Action)Delegate.CreateDelegate(typeof(Action), s, Method(s, "StepDefences", 0)); var slow = (Func<int, float>)Delegate.CreateDelegate(typeof(Func<int, float>), s, Method(s, "DefenceSlow", 1));
        var lit = (Action)Delegate.CreateDelegate(typeof(Action), s, Method(s, "MakeLit", 0)); var seen = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), s, Method(s, "BugSeenNow", 0));
        var lights = new LightView[16]; var pieces = new PieceView[512]; for (var n = 0; n < 50; n++) { step(); slow(blade); lit(); seen(); s.CopyLights(lights); s.CopyPieces(pieces); }
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var n = 0; n < 200; n++) { step(); slow(blade); lit(); seen(); s.CopyLights(lights); s.CopyPieces(pieces); } var made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(made == 0, $"{made} bytes made in 200 ticks"); Assert.True(s.CopyLights(lights) == 1 && s.CopyPieces(pieces) > 40);
    }

    /// <summary>B10 check 8: saved and loaded in the middle of a night fight with cut wire and a blinded spotlight: the same pieces and the same light, and the war goes on.</summary>
    [Fact]
    public void ANightFightSavesAndLoads()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dirtside defence tests", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder); var file = Path.Combine(folder, "night.war");
        try
        {
            using var s = BattleSim.NewWar(5, Small, With(("planet.look.day.start", 0f))); Steps(s, 12); var (x, z) = Away(s, 250); var wire = Build(s, "barbed_wire", x, z, 0, 40); var light = Build(s, "spotlight", x - 60, z, MathF.PI / 2); Steps(s, 24);
            var bk = Book(s); Call(s, "HurtPiece", bk, bk.First[wire.Slot] + 2, 10000f, (ushort)1, -1); Call(s, "BlindLights", light.X, light.Z); Put(s, 0, x - 10, z, 20); Steps(s, 20);
            WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 7), 1, "", "test")).Write(file);
            using var l = WarSave.Load(file); Assert.Empty(l.DiffersFrom(s)); var lb = Book(l);
            Assert.Equal(bk.State.AsSpan(0, bk.N).ToArray(), lb.State.AsSpan(0, lb.N).ToArray()); Assert.True(lb.Blinded[light.Slot]); Assert.Equal(DefenceBook.Cut, lb.State[bk.First[wire.Slot] + 2]); Assert.InRange(l.Night, 0.99f, 1.01f);
            Steps(l, 60); Steps(s, 60); Assert.True(lb.Blinded[light.Slot] && Book(s).Blinded[light.Slot]);
        }
        finally { try { Directory.Delete(folder, true); } catch (IOException) { } }
    }
}
