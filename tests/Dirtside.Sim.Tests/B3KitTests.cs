using System.Numerics;
using System.Reflection;
using Dirtside.Sim;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Sim.Tests;

/// <summary>Build 3, kit-vet (item 23): squad kit at the fitting hall, and veterancy earned only in battle. Quick "does it work and not break" checks; the feel is the owner's to judge.</summary>
public class B3KitTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static BattleData With(params (string, float)[] changed) => BattleNumbers.Own(0, 0).Make(changed.ToDictionary(c => c.Item1, c => c.Item2));
    private static object Field(object o, string name) => o.GetType().GetField(name, Any)!.GetValue(o)!;
    private static object? Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Any)!.Invoke(o, args);
    private static Body[] Bodies(BattleSim s) => (Body[])Field(s, "_b");
    private static Squad[] Soldiers(BattleSim s) => ((Squad[])Field(s, "_squads")).Where(x => x.Able > 3 && x.Trade == Trade.Soldiers).ToArray();
    private static void Know(BattleSim s, params string[] research) { var known = (HashSet<string>)Field(Field(s, "_w"), "Known"); foreach (var r in research) known.Add(r); }
    private static int Kit(BattleSim s, string name) { var k = new KitInfo[16]; var n = s.CopyKits(k); return k[..n].First(x => x.Name == name).Number; }
    private static int Count(BattleSim s, Squad q, Role role) { var b = Bodies(s); var n = 0; for (var i = q.First; i < q.First + q.Count; i++) if (b[i].Act != Act.Dead && b[i].Role == role) n++; return n; }
    private static int Iron(BattleSim s) => (int)Call(s, "Stored", Side.Humans, Good.Iron)!;
    private static BattleSim War(int squads) { var s = BattleSim.NewWar(5, new WarSetup(Half: 600, Apart: 600, Squads: squads, Bugs: 0, Stock: 4), With(("war.start.engineers", 0), ("war.steady.landed", 0))); for (var t = 0; t < 40; t++) s.Step(); return s; }

    /// <summary>A kit ordered at a fitting hall waits (unpaid) while its squad is far off, then is fitted and paid once when the squad comes; a third kit is refused (two slots).</summary>
    [Fact]
    public void AKitWaitsForItsSquadThenFitsPaidOnceAndAThirdIsRefused()
    {
        using var s = War(1); var q = Soldiers(s)[0]; Know(s, "field_kit", "second_gun", "short_guns", "baskets");
        var kinds = s.BuildingKinds; var kind = Enumerable.Range(0, kinds.Count).First(k => kinds[k].Name == "fitting_hall");
        var hall = Call(s, "Place", kind, q.X + 200, q.Z, 0f, 1f)!; var number = (int)Field(hall, "Number"); var queue = (List<int>)Field(hall, "Queue");
        int gun = Kit(s, "kit_gun"), shortGuns = Kit(s, "kit_short_guns"), basket = Kit(s, "kit_basket"); var price = ((BattleData)Field(s, "_d")).Kits[gun].Iron;
        var gunners = Count(s, q, Role.Gunner); var iron = Iron(s);
        s.Give(new Order(OrderKind.Make, number, q.I + 1, What: gun)); for (var t = 0; t < 20 * 10; t++) s.Step();
        Assert.Single(queue); Assert.Equal(gunners, Count(s, q, Role.Gunner)); Assert.Equal(iron, Iron(s)); Assert.Contains("must come", (string)Field(hall, "Why"));
        s.Do(new Cheat(CheatKind.Bring, q.I, 0, q.X + 200, q.Z + 20)); for (var t = 0; t < 20 * 60 && queue.Count > 0; t++) s.Step();
        Assert.Empty(queue); Assert.Equal(gunners + 1, Count(s, q, Role.Gunner)); for (var t = 0; t < 20 * 10; t++) s.Step(); Assert.Equal(iron - price, Iron(s)); // paid once, and only once
        s.Give(new Order(OrderKind.Make, number, q.I + 1, What: shortGuns)); for (var t = 0; t < 20 * 40 && queue.Count > 0; t++) s.Step(); Assert.Equal(3, Count(s, q, Role.Shortgun));
        s.Give(new Order(OrderKind.Make, number, q.I + 1, What: basket)); Assert.Empty(queue); // no free slot: refused at once
        s.Give(new Order(OrderKind.Make, number, q.I + 1, What: gun)); Assert.Empty(queue); // and never the same kit twice
    }

    /// <summary>A new man in a dead Flamer's place is a Flamer, with the kit and a full flamer, but green: veterancy goes with the dead.</summary>
    [Fact]
    public void ARefillIntoADeadFlamersPlaceIsAGreenFlamer()
    {
        using var s = War(1); var q = Soldiers(s)[0]; var b = Bodies(s); var burner = Kit(s, "kit_burner"); Call(s, "Fit", q, burner);
        var f = Enumerable.Range(q.First, q.Count).Single(i => b[i].Role == Role.Flamer); b[f].Xp = 500; b[f].Level = 3; Assert.True((b[f].Kit & 1 << burner) != 0);
        Call(s, "Kill", f, Vector3.Zero, 0f, 0f); Assert.Equal(1, (int)Call(s, "Refill", q.I, 1, q.X, q.Z)!);
        Assert.True(b[f].Alive && b[f].Role == Role.Flamer, $"the new man is a {b[f].Role}"); Assert.True((b[f].Kit & 1 << burner) != 0, "the new man has no burner kit");
        Assert.Equal(0f, b[f].Xp); Assert.Equal(0, b[f].Level); Assert.Equal(((BattleData)Field(s, "_d")).Flamer.Magazine, b[f].Rounds);
    }

    /// <summary>Experience comes from contact only: a squad with bugs in front of it for 60 s is blooded (level 1); a squad far away, given orders and with the ship making things, stays at 0.</summary>
    [Fact]
    public void ExperienceComesFromContactOnly()
    {
        using var s = War(2); var all = Soldiers(s); var (a, far) = (all[0], all[1]); var b = Bodies(s); s.Do(new Cheat(CheatKind.Bring, far.I, 0, a.X - 400, a.Z)); for (var t = 0; t < 40; t++) s.Step();
        var kind = Enumerable.Range(0, s.Puttable.Count).First(k => s.Puttable[k].Side == Side.Bugs); s.Do(new Cheat(CheatKind.Put, kind, 6, a.X + 30, a.Z)); s.Do(new Cheat(CheatKind.FreezeBugs, 1)); s.Step();
        for (var i = 0; i < b.Length; i++) if (b[i].Side == Side.Bugs && b[i].Alive && !b[i].Gone) b[i].Hp = 1e9f; // nobody dies: no kills, only contact
        var officer = s.Makes.First(m => m.Made == Made.Officer).Number; s.Give(new Order(OrderKind.Make, s.War.Ours, What: officer));
        for (var t = 0; t < 20 * 61; t++) { s.Step(); if (t % 200 == 0) s.Give(new Order(OrderKind.Move, far.I, far.X + (t % 400 == 0 ? 20 : -20), far.Z)); }
        for (var i = a.First; i < a.First + a.Count; i++) if (b[i].Able) Assert.True(b[i].Level >= 1, $"a man of the squad in contact is at level {b[i].Level} ({b[i].Xp:0.0} xp)");
        for (var i = far.First; i < far.First + far.Count; i++) if (b[i].Alive) Assert.True(b[i].Xp == 0 && b[i].Level == 0, $"a man never in contact has {b[i].Xp:0.0} xp");
    }

    /// <summary>Every job has a weapon (none crash on the new kit jobs), and kit and experience come back after saving and loading.</summary>
    [Fact]
    public void EveryRoleHasAWeaponAndKitAndExperienceAreSaved()
    {
        using var s = War(1); foreach (var r in Enum.GetValues<Role>()) Assert.NotNull(Call(s, "WeaponFor", r));
        var q = Soldiers(s)[0]; var b = Bodies(s); var plate = Kit(s, "kit_plate"); Call(s, "Fit", q, plate); Call(s, "Fit", q, Kit(s, "kit_marksman")); b[q.First].Xp = 95; for (var t = 0; t < 10; t++) s.Step(); // his squad thinks every 5 ticks: his level follows
        var file = Path.Combine(Path.GetTempPath(), $"b3kit-{Environment.ProcessId}.war");
        try
        {
            WarSave.Take(s, new SaveInfo("test", "own", new DateTime(2026, 12, 5), 1, "", "test")).Write(file); using var l = WarSave.Load(file); var c = Bodies(l);
            Assert.True((c[q.First].Kit & 1 << plate) != 0, "the plate was lost"); Assert.Equal(b[q.First].Xp, c[q.First].Xp); Assert.Equal(b[q.First].Level, c[q.First].Level); Assert.True(c[q.First].Level >= 2, "95 xp isn't seasoned");
            Assert.Equal(1, Enumerable.Range(q.First, q.Count).Count(i => c[i].Role == Role.Marksman && c[i].Alive));
        }
        finally { File.Delete(file); }
    }
}
