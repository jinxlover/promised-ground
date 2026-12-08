using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// v0.1.2 (ui-build W4; B13 gap 48): saved layouts. The copy in hand is kept under a typed name, one file each in the player's settings folder (layouts/&lt;name&gt;.json), and comes
/// back in any war from the build menu's "Saved layouts". Buildings are kept by their war.json name, so a layout still loads after the numbers change; a kind the war doesn't have is
/// left out. Read once and again only after a change (never each frame).
/// </summary>
public static class LayoutStore
{
    /// <summary>One piece as kept on disk.</summary>
    public sealed record Part(string Kind, float X, float Z, float Yaw, float Long);
    public sealed record Layout(string Name, Part[] Parts);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    private static string? _folder; private static List<Layout>? _all;
    /// <summary>Where they are kept: the player's settings folder (tests set another).</summary>
    public static string Folder { get => _folder ?? Path.Combine(SettingsState.Usual, "layouts"); set { _folder = value; _all = null; Made.Clear(); } }
    public const int MostName = 32;

    /// <summary>Every saved layout, by name (read again only after a change).</summary>
    public static IReadOnlyList<Layout> All => _all ??= Read();

    private static List<Layout> Read()
    {
        var list = new List<Layout>(); if (!Directory.Exists(Folder)) return list;
        foreach (var f in Directory.EnumerateFiles(Folder, "*.json"))
            try { if (JsonSerializer.Deserialize<Layout>(File.ReadAllText(f), Json) is { Name.Length: > 0, Parts: not null } l) list.Add(l); }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or NotSupportedException) { GameLog.Say(Area.Files, $"WRONG: a saved layout could not be read: {f}: {e.Message}"); }
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase)); return list;
    }

    /// <summary>The name as kept: letters, digits, spaces, - and _ only, at most <see cref="MostName"/> long; "" if nothing is left.</summary>
    public static string Clean(string name) { var s = new string([.. name.Where(ch => char.IsLetterOrDigit(ch) || ch is ' ' or '-' or '_')]).Trim(); return s.Length > MostName ? s[..MostName].Trim() : s; }

    /// <summary>Keeps the pieces under this name (over one of the same name). False: no name, or nothing to keep, or the disk refused.</summary>
    public static bool Save(string name, ReadOnlySpan<CopyTool.Piece> pieces, IReadOnlyList<BuildingInfo> kinds)
    {
        name = Clean(name); if (name == "" || pieces.Length == 0) return false; var parts = new List<Part>(pieces.Length);
        foreach (var p in pieces) if ((uint)p.Kind < (uint)kinds.Count) parts.Add(new Part(kinds[p.Kind].Name, Round(p.X), Round(p.Z), Round(p.Yaw), Round(p.Long)));
        try { Directory.CreateDirectory(Folder); File.WriteAllText(FileOf(name), JsonSerializer.Serialize(new Layout(name, [.. parts]), Json)); _all = null; return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GameLog.Say(Area.Files, $"WRONG: the layout could not be saved: {e.Message}"); return false; }
    }

    private static readonly Dictionary<Layout, (IReadOnlyList<BuildingInfo> Kinds, CopyTool.Piece[] Pieces)> Made = [];
    /// <summary>A layout's pieces for this war's kinds (kinds it doesn't have are left out); kept, and made again only when the list of kinds is a new one (review: the menu draws
    /// them every frame).</summary>
    public static CopyTool.Piece[] Pieces(Layout l, IReadOnlyList<BuildingInfo> kinds)
    {
        if (Made.TryGetValue(l, out var had) && ReferenceEquals(had.Kinds, kinds)) return had.Pieces; if (Made.Count > 64) Made.Clear(); var made = MakePieces(l, kinds); Made[l] = (kinds, made); return made;
    }
    private static CopyTool.Piece[] MakePieces(Layout l, IReadOnlyList<BuildingInfo> kinds)
    {
        var list = new List<CopyTool.Piece>(l.Parts.Length);
        foreach (var p in l.Parts) { var k = -1; for (var i = 0; i < kinds.Count; i++) if (kinds[i].Name == p.Kind) { k = i; break; } if (k >= 0 && float.IsFinite(p.X + p.Z + p.Yaw + p.Long)) list.Add(new CopyTool.Piece(k, p.X, p.Z, p.Yaw, MathF.Max(0, p.Long))); }
        return [.. list];
    }

    /// <summary>Takes a saved layout away (the player's own x beside it).</summary>
    public static void Forget(string name) { try { var f = FileOf(Clean(name)); if (File.Exists(f)) File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GameLog.Say(Area.Files, $"WRONG: the layout could not be removed: {e.Message}"); } _all = null; }

    private static string FileOf(string clean) => Path.Combine(Folder, clean + ".json");
    private static float Round(float v) => MathF.Round(v * 100) / 100;
}
