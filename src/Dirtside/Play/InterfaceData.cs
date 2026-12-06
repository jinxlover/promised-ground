using System.Text.Json;
using Dirtside.Assets;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// How the interface looks and answers (data/interface.json). Read once, walking up the folders from the assets as <see cref="Crowd.CrowdPaint"/> does;
/// a missing file, a missing key or a broken file keeps the defaults written here. Only the picture reads it: nothing here is a rule of the game.
/// </summary>
public sealed class InterfaceData
{
    public HoverData Hover { get; init; } = new(); public StripData Strip { get; init; } = new(); public GoingData Going { get; init; } = new(); public BareData Bare { get; init; } = new();
    public StyleData Style { get; init; } = new(); public BadgeData Badge { get; init; } = new(); public BunkerLook Bunker { get; init; } = new();
    // Build 5 (C0): the profile cards (select W1), ghosts and the influence line (ghosts W3), the research search (research-ui), the squad signs (signs).
    public ProfileData Profile { get; init; } = new(); public GhostLook Ghost { get; init; } = new(); public InfluenceLook Influence { get; init; } = new();
    public ResearchLook Research { get; init; } = new(); public SignsData Signs { get; init; } = new();

    /// <summary>The one copy, read at first use.</summary>
    public static InterfaceData Now => Loaded.Value;
    private static readonly Lazy<InterfaceData> Loaded = new(Load);
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    private static InterfaceData Load()
    {
        try
        {
            var path = ""; for (var d = new DirectoryInfo(AssetFolder.Find()); d is not null && !File.Exists(path); d = d.Parent) path = Path.Combine(d.FullName, "data", "interface.json");
            return File.Exists(path) ? Read(File.ReadAllText(path)) : new InterfaceData();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or AssetException) { return new InterfaceData(); }
    }

    /// <summary>From the text of an interface.json; the defaults where it says nothing or can't be read.</summary>
    public static InterfaceData Read(string text) { try { return JsonSerializer.Deserialize<InterfaceData>(text, Json) ?? new InterfaceData(); } catch (JsonException) { return new InterfaceData(); } }
}

/// <summary>Tips and labels under the mouse. Delay, Linger, Reshow: seconds. NearLabel: metres from the mouse at which a building's label shows.</summary>
public sealed class HoverData { public float Delay { get; init; } = 0.4f; public float Linger { get; init; } = 0.15f; public float Reshow { get; init; } = 0.5f; public float NearLabel { get; init; } = 40; }

/// <summary>The strip of cards. RevealPoints: the mouse this near the edge shows it. Seconds for HideAfter, SlideSeconds, ArrowRepeat; points for the cells.</summary>
public sealed class StripData
{
    public float RevealPoints { get; init; } = 24; public float HideAfter { get; init; } = 0.6f; public float SlideSeconds { get; init; } = 0.12f; public float CellWide { get; init; } = 56; public float CellHigh { get; init; } = 34;
    public float ArrowRepeat { get; init; } = 0.12f;
}

/// <summary>Ghosts of where a moving squad will stand: their alpha, shown while the squad is further than AwayMetres from them.</summary>
public sealed class GoingData { public float Alpha { get; init; } = 0.7f; public float AwayMetres { get; init; } = 3; }

/// <summary>The interface hidden (F10): seconds the note stays.</summary>
public sealed class BareData { public float NoteSeconds { get; init; } = 2; }

/// <summary>The one style set (plan H, item 20). Colours linear r, g, b, a; sizes in points; Goods: the resource strip's order.</summary>
public sealed class StyleData
{
    public float[] Glass { get; init; } = [0.010f, 0.010f, 0.011f, 0.62f]; public float[] GlassStrip { get; init; } = [0.010f, 0.010f, 0.011f, 0.50f];
    public float TitleHairline { get; init; } = 0.12f; public float Edge { get; init; } = 1; public float EdgeAlpha { get; init; } = 0.10f; public float Plate { get; init; } = 0.55f; public float Tip { get; init; } = 0.85f; public float Round { get; init; } = 3;
    public float Pad { get; init; } = 8; public float Row { get; init; } = 22; public float StripRow { get; init; } = 20; public float Gap { get; init; } = 4; public float TitleBar { get; init; } = 22;
    public float TextBody { get; init; } = 14; public float TextSmall { get; init; } = 12; public float TextStrip { get; init; } = 13; public float TextTitle { get; init; } = 13;
    public float ShadowOffset { get; init; } = 1; public float ShadowAlpha { get; init; } = 0.6f; public float ShadowBelow { get; init; } = 0.75f;
    public float HoverFrom { get; init; } = 0.05f; public float HoverTo { get; init; } = 0.14f; public float Underline { get; init; } = 3;
    public float ScaleWidth { get; init; } = 1920; public float ScaleHeight { get; init; } = 1080;
    public float TopBar { get; init; } = 24; public float NoticeY { get; init; } = 34; public float PanelsY { get; init; } = 32;
    public float Cell { get; init; } = 124; public float Square { get; init; } = 8; public float AmountSlot { get; init; } = 40; public float FillLine { get; init; } = 2; public float FillAlpha { get; init; } = 0.25f; public float FullAt { get; init; } = 0.9f;
    public Good[] Goods { get; init; } = [Good.Rounds, Good.Shells, Good.Iron, Good.Copper, Good.Coal, Good.Food];
}

/// <summary>The amber "!" on a building with a problem: offset from its label and size in points, and alphas.</summary>
public sealed class BadgeData { public float OffsetX { get; init; } = 18; public float OffsetY { get; init; } = 20; public float Size { get; init; } = 16; public float Fill { get; init; } = 0.45f; public float Outline { get; init; } = 0.6f; public float Open { get; init; } = 0.3f; }

/// <summary>Build 5 (AA 4): the men's profile cards when several are picked. Card: width, height (points); Gap between cards; Most cards before a "+n"; Bars: health, kit, rank.</summary>
public sealed class ProfileData { public float[] Card { get; init; } = [38, 50]; public float Gap { get; init; } = 4; public int Most { get; init; } = 24; public int Bars { get; init; } = 3; }

/// <summary>Build 5 (X 9): ghosts of buildings. Colours linear r, g, b, a: one that may go there, one refused, one waiting for goods, one ordered (queued); the waiting icon flashes every Flash seconds.
/// Opacity: the fill seen face-on; Rim: at grazing edges; XRay: what shows behind the land or a building; Mix: how far its own colours go toward the tint; Band: the faint band rising through it;
/// Bias: depth share by which the scene must be nearer before the ghost counts as behind it (b5-ghosts).</summary>
public sealed class GhostLook
{
    public float[] Good { get; init; } = [0.35f, 0.8f, 0.45f, 0.45f]; public float[] Refused { get; init; } = [0.9f, 0.25f, 0.2f, 0.45f]; public float[] Waiting { get; init; } = [0.95f, 0.7f, 0.2f, 0.45f];
    public float[] Queued { get; init; } = [0.7f, 0.82f, 0.95f, 0.4f];
    public float Flash { get; init; } = 1;
    public float Opacity { get; init; } = 0.35f; public float Rim { get; init; } = 0.8f; public float XRay { get; init; } = 0.15f; public float Mix { get; init; } = 0.6f; public float Band { get; init; } = 0.08f; public float Bias { get; init; } = 0.003f;
    /// <summary>A colour as Vector4 (missing parts: the defaults' look).</summary>
    public static System.Numerics.Vector4 Of(float[] c) => new(c.Length > 0 ? c[0] : 1, c.Length > 1 ? c[1] : 1, c.Length > 2 ? c[2] : 1, c.Length > 3 ? c[3] : 0.45f);
}

/// <summary>Build 5 (Z5 6): the influence line, shown only while placing outside. Colour linear r, g, b; Alpha; Feather (m); FadeIn and FadeOut (s); Flash: seconds after a refused click.</summary>
public sealed class InfluenceLook { public float[] Colour { get; init; } = [1f, 0.92f, 0.8f]; public float Alpha { get; init; } = 0.6f; public float Feather { get; init; } = 4; public float FadeIn { get; init; } = 0.25f; public float FadeOut { get; init; } = 1; public float Flash { get; init; } = 2; }

/// <summary>Build 5 (AE 22): the research tree's search bar: its width (points) and the fewest letters before it searches.</summary>
public sealed class ResearchLook { public float SearchWide { get; init; } = 240; public int SearchFrom { get; init; } = 1; }

/// <summary>Build 5 (AE): squad signs on the map. Moving faster than JoinBelow (m/s) a sign is never joined with others.</summary>
public sealed class SignsData { public float JoinBelow { get; init; } = 2; }

/// <summary>Camera metres: nearer than RoofFrom a bunker is drawn cut away, further its roof shows.</summary>
public sealed class BunkerLook { public float RoofFrom { get; init; } = 90; }

