using System.Text.RegularExpressions;
using Dirtside.Sim;
using Dirtside.Sim.Battle;

namespace Dirtside.Sim.Tests;

/// <summary>v0.1.2 contracts (C0): crash and break checks only, each seconds long (docs/reports/v012-contracts.md). A war runs with the removals in; every number has its settings
/// line; no player word says "Rounds" and First is gone; the day clock stays finite. Each was seen failing once on purpose.</summary>
public class V012ContractsTests
{
    private static readonly WarSetup Small = new(Half: 600, Apart: 600, Squads: 3, Bugs: 300);

    /// <summary>Check 1: a war starts and steps a few hundred ticks with belts, power, the fence, news and the tutorial gone, and the new data loaded. Break: a removed row back in war.json.</summary>
    [Fact]
    public void A_war_runs_with_the_removals_in()
    {
        using var s = BattleSim.NewWar(5, Small); for (var i = 0; i < 400; i++) s.Step(); Assert.True(s.Building(s.War.Ours, out _));
        foreach (var gone in (string[])["belt", "arm", "small_pole", "medium_pole", "big_pole", "pipe", "offshore_pump", "boiler", "steam_engine", "electric_mine", "electric_furnace", "sonic_fence"])
            Assert.DoesNotContain(s.BuildingKinds, k => k.Name == gone);
        foreach (var gone in (string[])["steam_power", "power_lines", "electric_mining", "electric_smelting", "automation", "logistics", "thumpers", "bigger_trucks"]) Assert.DoesNotContain(s.Makes, m => m.Name == gone);
        foreach (var type in (string[])["PowerNet", "YardBook", "FenceBook", "News", "NewsKind"]) Assert.DoesNotContain(typeof(BattleSim).Assembly.GetTypes(), t => t.Name == type);
        Assert.False(Enum.IsDefined(typeof(HappeningKind), "Alarm")); Assert.False(Enum.IsDefined(typeof(OrderKind), "First"));
        var d = s.Data; Assert.Equal(30, d.Population.ShipBeds); Assert.True(1200 + 4 * d.Hive.Colonies!.Most + d.Stacks.Most <= IWar.MostBuildings);
        Assert.Equal(15, d.Makes.First(m => m.Name == "plough").Steel); Assert.Contains(d.Buildings, b => b.Name == "home" && b.Beds == 6); Assert.NotEmpty(d.Kills.Moves!);
        Assert.Equal("Laser cartridges", d.Recipes.First(r => r.Makes == Good.Cartridges).Shown);
    }

    /// <summary>Check 2: war.json and settings.json load, and every number in the files has its settings line (and every line means a number). Break: drop a line.</summary>
    [Fact]
    public void Every_number_has_its_settings_line()
    {
        var n = BattleNumbers.Own(3000, 300); Assert.True(n.Faults.Count == 0, string.Join("\n", n.Faults)); Assert.NotNull(BattleData.Load().Look.Day);
        var twice = n.All.GroupBy(x => x.Tab + ": " + x.Name).Where(g => g.Count() > 1).Select(g => $"{g.Key} ({string.Join(", ", g.Select(x => x.Key))})").ToList();
        Assert.True(twice.Count == 0, "one name twice on a tab:\n" + string.Join("\n", twice));
    }

    /// <summary>Check 3 (the rules' side; the window's is Dirtside.Tests.V012ContractsTests): no shown name, means or settings line says "Rounds"; no "First" button word. Break: "Rounds" back on the recipe.</summary>
    [Fact]
    public void No_player_word_says_rounds()
    {
        var bad = new List<string>(); var word = new Regex(@"\bRounds\b", RegexOptions.IgnoreCase); // "a round" (one shell, or round about) is plain English; "rounds" was the good
        foreach (var file in (string[])["war.json", "settings.json"])
        {
            var text = BattleData.Read(file).GetRawText();
            foreach (Match m in Regex.Matches(text, "\"(shown|means|name|many|one)\": \"((?:[^\"\\\\]|\\\\.)*)\"")) if (word.IsMatch(m.Groups[2].Value)) bad.Add($"{file}: {m.Groups[2].Value}");
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>Check 4: the day clock is finite and Night stays in 0..1 across two days, with no night when the length is 0 or less, and odd numbers. Break: drop the clamp.</summary>
    [Fact]
    public void The_day_clock_is_finite()
    {
        foreach (var day in (BattleData.DayLook[])[new(), new(Length: 0), new(Length: -5), new(Length: 60, Night: 1.5f), new(Length: 1440, Start: float.NaN, NoonHeight: float.NaN)])
            for (var t = 0d; t < 2 * 1440 * ISimView.TicksPerSecond; t += 97)
            {
                float night = DayTime.Night(t, day), hour = DayTime.Hour(t, day), sun = DayTime.SunHeight(t, day);
                Assert.True(float.IsFinite(night) && night is >= 0 and <= 1, $"night {night} at {t}"); Assert.True(float.IsFinite(hour) && hour is >= 0 and < 24, $"hour {hour}"); Assert.True(float.IsFinite(sun), $"sun {sun}");
                if (!(day.Length > 0)) Assert.Equal(0, night);
            }
        Assert.True(DayTime.Night(0, new BattleData.DayLook(Start: 0)) > 0.9f, "midnight is not night"); Assert.Equal(0, DayTime.Night(0, new BattleData.DayLook(Start: 0.5f)));
        using var s = BattleSim.NewWar(5, Small); s.Step(); Assert.InRange(s.Night, 0, 1); Assert.InRange(s.DayAt(s.Tick).Hour, 0, 24);
    }
}
