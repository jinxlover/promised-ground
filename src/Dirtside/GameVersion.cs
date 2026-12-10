using System.Globalization;
using System.Reflection;

namespace Dirtside;

/// <summary>
/// Build 5: the game's version, from Directory.Build.props (one line for every project). <see cref="Shown"/> is what a player reads ("v0.1"; "v0.1.1" for 0.1.1: a trailing ".0"
/// is dropped); <see cref="Full"/> ("0.1.0+commit date") goes into logs, tapes, saves and problem reports.
/// </summary>
public static class GameVersion
{
    private static readonly string Informational = typeof(GameVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";

    /// <summary>v0.3 (online): "0.3.0+commit": the number and the commit, the same on every PC that unpacked the same zip (no local date, unlike <see cref="Full"/>).
    /// Online, only games of exactly this build meet (docs/ONLINE.md "Builds").</summary>
    public static string Build => Informational;

    /// <summary>The number alone: "0.1.0".</summary>
    public static string Number { get; } = Informational.Split('+')[0];

    /// <summary>"0.1.0+commit 2026-12-05 14:00": the number, the commit it was built from, and when the rules were built.</summary>
    public static string Full { get; } = Informational + " " + File.GetLastWriteTime(typeof(Sim.Battle.BattleSim).Assembly.Location is { Length: > 0 } l ? l : Environment.ProcessPath ?? "").ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>What a player reads: "v0.1".</summary>
    public static string Shown { get; } = ShownOf(Number);

    /// <summary>"0.1.0" is "v0.1", "0.1.1" is "v0.1.1", "1.0.0" is "v1.0": a trailing ".0" of the third number is dropped. Anything after a '+' or '-' is left out.</summary>
    public static string ShownOf(string number)
    {
        var n = number.Split('+', '-')[0].Trim(); var parts = n.Split('.'); if (parts.Length >= 3 && parts[2] == "0") n = string.Join('.', parts[..2]); return "v" + n;
    }
}
