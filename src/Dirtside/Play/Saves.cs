using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Dirtside.Sim.Battle;
using Dirtside.Sim.Save;

namespace Dirtside.Play;

/// <summary>A field of a part of the window (<see cref="IPlayPart"/>) that belongs to the war, not to the player's habits: it is saved with the war and put back. Anything JSON can hold.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class KeptAttribute : Attribute;

/// <summary>The saves on the disk: which there are, what they are called, which one the next automatic save replaces. Knows nothing of the window.</summary>
public static class Saves
{
    public const int Ring = 5, Wide = 128, High = 72; private const string End = ".war";
    /// <summary>Beside the player's other files (<see cref="SettingsState.Usual"/> is the one place that name is).</summary>
    public static string Home => Path.Combine(SettingsState.Usual, "saves");
    public static string Quick => Path.Combine(Home, "quick" + End);
    /// <summary>The save the war that is running was opened from, kept for problem reports: the file itself may be replaced meanwhile.</summary>
    public static string Began => Path.Combine(SettingsState.Usual, "began" + End);

    /// <summary>A file and what it says; Look is null when it can't be read, and Trouble says why.</summary>
    public sealed record Entry(string File, SaveLook? Look, string Trouble)
    {
        public string Name => Look?.Info.Name is { Length: > 0 } n ? n : Path.GetFileNameWithoutExtension(File); public DateTime Date => Look?.Info.Date ?? System.IO.File.GetLastWriteTime(File);
    }

    /// <summary>All saves, the newest first. Reads only their heads.</summary>
    public static List<Entry> List()
    {
        var l = new List<Entry>(); if (!Directory.Exists(Home)) return l; foreach (var f in Directory.GetFiles(Home, "*" + End)) try { l.Add(new Entry(f, WarSave.Look(f), "")); } catch (Exception e) when (e is SaveTrouble or IOException or UnauthorizedAccessException) { l.Add(new Entry(f, null, e.Message)); }
        return [.. l.OrderByDescending(e => e.Date)];
    }

    /// <summary>The file for a name the player typed, or null: no name.</summary>
    public static string? FileFor(string name)
    {
        var bad = Path.GetInvalidFileNameChars(); var n = string.Concat(name.Trim().Select(c => bad.Contains(c) ? '-' : c)).TrimEnd('.', ' '); if (n.Length > 80) n = n[..80].TrimEnd(); if (n == "") return null;
        if (n.Equals("quick", StringComparison.OrdinalIgnoreCase) || n.StartsWith("auto ", StringComparison.OrdinalIgnoreCase) || n.ToUpperInvariant().Split('.')[0] is "CON" or "PRN" or "AUX" or "NUL" || n.Length == 4 && (n.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || n.StartsWith("LPT", StringComparison.OrdinalIgnoreCase))) n += " (mine)"; return Path.Combine(Home, n + End);
    }

    /// <summary>
    /// Where the next automatic save goes: a free place of the ring, or the oldest one, but as long as possible never the last one of another war, so that trying new wars for an evening doesn't cost the old one.
    /// </summary>
    public static string NextAuto(string war, string? home = null)
    {
        var l = new List<(string File, DateTime Date, string War)>(); for (var i = 1; i <= Ring; i++) { var f = Path.Combine(home ?? Home, $"auto {i}{End}"); if (!File.Exists(f)) return f; try { var k = WarSave.Look(f).Info; l.Add((f, k.Date, k.War)); } catch (Exception e) when (e is SaveTrouble or IOException or UnauthorizedAccessException) { return f; } }
        if (l.Where(x => x.War == war).OrderBy(x => x.Date).ToArray() is { Length: > 2 } own) return own[0].File; var only = l.GroupBy(x => x.War).Select(g => g.MaxBy(x => x.Date).File).ToHashSet(); return l.Where(x => !only.Contains(x.File)).OrderBy(x => x.Date).Select(x => x.File).FirstOrDefault() ?? l.MinBy(x => x.Date).File;
    }

    /// <summary>How the war stands, in a few words. Build 5 (gaps; item 14, fog): only what our side knows: the Hive's health once it is found, and no count of the bugs (most are unseen).</summary>
    public static string Line(BattleSim s)
    {
        var w = s.War; var end = s.End == BattleEnd.None ? "" : PlayApp.EndWords(s.End, s.PlayerSide) + (s.End is BattleEnd.Won or BattleEnd.Lost ? $", {Hours(s.Tick / (double)Dirtside.Sim.ISimView.TicksPerSecond)}. " : ". "); // v0.1.2 (app; B13 gap 56): the save says how the war ended, and when
        if (s.PlayerSide == Dirtside.Sim.Side.Bugs) return string.Create(CultureInfo.InvariantCulture, $"{end}Hive {w.OursHealth * 100:0} %, {(w.HiveFound || s.End != BattleEnd.None ? $"Ship {w.TheirsHealth * 100:0} %" : "Ship not found")}. {w.Bugs:N0} bugs."); // v0.2.1: a war played as the bugs, as the bugs know it
        return string.Create(CultureInfo.InvariantCulture, $"{end}Ship {w.OursHealth * 100:0} %, {(w.HiveFound || s.End != BattleEnd.None ? $"Hive {w.TheirsHealth * 100:0} %" : "Hive not found")}. {w.Soldiers:N0} soldiers{(w.Awake ? "" : ", the bugs asleep")}.");
    }

    public static string Hours(double seconds) => seconds < 60 ? "less than a minute" : seconds < 3600 ? $"{(int)seconds / 60} min" : $"{(int)seconds / 3600} h {(int)seconds / 60 % 60:00} min";

    // ---- What the window's parts keep

    private static IEnumerable<(string Key, FieldInfo Field)> KeptOf(object part) => part.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Where(f => f.IsDefined(typeof(KeptAttribute))).Select(f => ($"{part.GetType().Name}.{f.Name}", f)); private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    public static void Keep(IEnumerable<object> parts, Dictionary<string, JsonElement> into) { foreach (var p in parts) foreach (var (key, f) in KeptOf(p)) into[key] = JsonSerializer.SerializeToElement(f.GetValue(p), f.FieldType, Json); }
    /// <summary>What a newer or older window doesn't know is left as it begins.</summary>
    public static void PutBack(IEnumerable<object> parts, Dictionary<string, JsonElement> from) { foreach (var p in parts) foreach (var (key, f) in KeptOf(p)) if (from.TryGetValue(key, out var v)) try { if (v.Deserialize(f.FieldType, Json) is { } x && !(x is Array a && f.GetValue(p) is Array b && a.Length != b.Length)) f.SetValue(p, x); } catch (JsonException) { } }
}
