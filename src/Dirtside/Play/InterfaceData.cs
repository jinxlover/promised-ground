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
    public StyleData Style { get; init; } = new(); public BadgeData Badge { get; init; } = new(); public BunkerLook Bunker { get; init; } = new(); public HintsData Hints { get; init; } = new();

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

/// <summary>Camera metres: nearer than RoofFrom a bunker is drawn cut away, further its roof shows.</summary>
public sealed class BunkerLook { public float RoofFrom { get; init; } = 90; }

/// <summary>Tips for things that aren't buttons (<see cref="IUi.Hint"/>).</summary>
public sealed class HintsData { public bool On { get; init; } = true; }
