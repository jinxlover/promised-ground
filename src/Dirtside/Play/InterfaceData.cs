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
    // v0.1.1 (C0): panning (keys W1), the tutorial box (tutorial W3), the small map (A3 note 18), tiles and cost cards (icons W1, cards W3).
    public CameraLook Camera { get; init; } = new(); public SmallMapLook SmallMap { get; init; } = new(); public CardsLook Cards { get; init; } = new();
    // v0.1.1 (owed-window): cargo trucks in hand.
    public TrucksLook Trucks { get; init; } = new();
    // v0.1.2 (C0): the hover's job label (rts-ui W4 draws it), by BodyJob name: the shortest plain words; {good} and {building} come from BodyView.JobOf.
    public Dictionary<string, string> Jobs { get; init; } = [];
    // v0.1.2 (app): the frame's time for the rules, the colour sets, the field book's words (AppLook.cs).
    public AppLook App { get; init; } = new(); public Dictionary<string, PaletteLook> Palettes { get; init; } = [];
    // v0.1.2 (cutaway W3): seeing inside buildings (Places/CutAway.cs).
    public CutawayLook Cutaway { get; init; } = new();
    // v0.1.2 (ui-build W4): the top bar's low-stock pulse and the supply flow lines.
    public LowStockLook LowStock { get; init; } = new(); public FlowLook Flow { get; init; } = new();
    // v0.1.2 (rtsui W4): seen before against in sight now (WarSight), health bars, labels, the hover, the compass, the many-squad line.
    public SightLook Sight { get; init; } = new(); public RtsLook Rts { get; init; } = new();
    // v0.3.2 (contract): the call bar (v032-orbit).
    public CallsLook Calls { get; init; } = new();
    // v0.3.3 (contract): the New Game page's presets (v033-playtest), the Make bar and the command panel's switch rows (v033-panel), the ages' words (v033-ages).
    public NewGameLook NewGame { get; init; } = new(); public MakeBarLook MakeBar { get; init; } = new(); public CommandPanelLook CommandPanel { get; init; } = new(); public AgesLook Ages { get; init; } = new();
    // v0.3.4 (v034-hand, B18): the reach rings while placing.
    public RingsLook Rings { get; init; } = new();
    // v0.3.10 (comments-bubble): what the men say (Labels.Speech.cs).
    public SpeechLook Speech { get; init; } = new();
    // v0.3.10 (v0310-hand): the airstrip in hand, on the land, on the maps and in its panel (StripTool.cs).
    public AirstripLook Airstrip { get; init; } = new();
    /// <summary>v0.3.10 (v0310-hand): the hangar in hand and in its panel (WarBar.Hangar.cs, WarPanels.Hangar.cs).</summary>
    public HangarLook Hangar { get; init; } = new();
    public CraftHandLook Craft { get; init; } = new();
    public RadioLook Radio { get; init; } = new();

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

/// <summary>Tips and labels under the mouse. Delay, Linger, Reshow: seconds. NearLabel: metres from the mouse at which a building's label shows. CallsTo: v0.3.9 (v039-signs): the widest view (m) in which a wounded man's call for a medic is drawn over him.</summary>
public sealed class HoverData { public float CallsTo { get; init; } = 220; public float Delay { get; init; } = 0.4f; public float Linger { get; init; } = 0.15f; public float Reshow { get; init; } = 0.5f; public float NearLabel { get; init; } = 40; }

/// <summary>The strip of cards. RevealPoints: the mouse this near the edge shows it. Seconds for HideAfter, SlideSeconds, ArrowRepeat; points for the cells.</summary>
public sealed class StripData
{
    public float RevealPoints { get; init; } = 24; public float HideAfter { get; init; } = 0.6f; public float SlideSeconds { get; init; } = 0.12f; public float CellWide { get; init; } = 72; public float CellHigh { get; init; } = 34;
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
    public Good[] Goods { get; init; } = [Good.Cartridges, Good.Shells, Good.Iron, Good.Copper, Good.Coal, Good.Food];
}

/// <summary>The amber "!" on a building with a problem: offset from its label and size in points, and alphas.</summary>
public sealed class BadgeData { public float OffsetX { get; init; } = 18; public float OffsetY { get; init; } = 20; public float Size { get; init; } = 16; public float Fill { get; init; } = 0.45f; public float Outline { get; init; } = 0.6f; public float Open { get; init; } = 0.3f; }

/// <summary>Build 5 (AA 4): the men's profile cards when several are picked. Card: width, height (points); Gap between cards; Most cards before a "+n"; Bars: health, kit, rank.</summary>
public sealed class ProfileData { public float[] Card { get; init; } = [38, 50]; public float Gap { get; init; } = 4; public int Most { get; init; } = 24; public int Bars { get; init; } = 4; }

/// <summary>Build 5 (X 9): ghosts of buildings. Colours linear r, g, b, a: one that may go there, one refused, one waiting for goods, one ordered (queued); the waiting icon flashes every Flash seconds.
/// Opacity: the fill seen face-on; Rim: at grazing edges; XRay: what shows behind the land or a building; Mix: how far its own colours go toward the tint; Band: the faint band rising through it;
/// Bias: depth share by which the scene must be nearer before the ghost counts as behind it (b5-ghosts).</summary>
public sealed class GhostLook
{
    public float[] Good { get; init; } = [0.35f, 0.8f, 0.45f, 0.45f]; public float[] Refused { get; init; } = [0.9f, 0.25f, 0.2f, 0.45f]; public float[] Waiting { get; init; } = [0.95f, 0.7f, 0.2f, 0.45f];
    public float[] Queued { get; init; } = [0.7f, 0.82f, 0.95f, 0.4f];
    public float Flash { get; init; } = 1;
    public float Opacity { get; init; } = 0.6f; public float Rim { get; init; } = 0.8f; public float XRay { get; init; } = 0.15f; public float Mix { get; init; } = 0.45f; public float Band { get; init; } = 0.08f; public float Bias { get; init; } = 0.003f;
    /// <summary>A colour as Vector4 (missing parts: the defaults' look).</summary>
    public static System.Numerics.Vector4 Of(float[] c) => new(c.Length > 0 ? c[0] : 1, c.Length > 1 ? c[1] : 1, c.Length > 2 ? c[2] : 1, c.Length > 3 ? c[3] : 0.45f);
}

/// <summary>Build 5 (Z5 6): the influence line, shown only while placing outside. Colour linear r, g, b; Alpha; Feather (m); FadeIn and FadeOut (s); Flash: seconds after a refused click.</summary>
public sealed class InfluenceLook { public float[] Colour { get; init; } = [1f, 0.92f, 0.8f]; public float Alpha { get; init; } = 0.6f; public float Feather { get; init; } = 4; public float FadeIn { get; init; } = 0.25f; public float FadeOut { get; init; } = 1; public float Flash { get; init; } = 2; }

/// <summary>Build 5 (AE 22): the research tree's search bar: its width (points) and the fewest letters before it searches.</summary>
public sealed class ResearchLook { public float SearchWide { get; init; } = 240; public int SearchFrom { get; init; } = 1; }

/// <summary>Build 5 (AE): squad signs on the map. Moving faster than JoinBelow (m/s) a sign is never joined with others.</summary>
public sealed class SignsData { public float JoinBelow { get; init; } = 2; }

/// <summary>v0.1.2 (cutaway W3, Places/CutAway.cs): a building is cut away when the camera is nearer than From metres (and it is in sight, with our men inside or picked).
/// Ease: seconds the cut takes to move; Above: metres over a floor the cut sits; Band: metres of the dithered edge.</summary>
public sealed class CutawayLook { public float From { get; init; } = 140; public float Ease { get; init; } = 0.3f; public float Above { get; init; } = 2.2f; public float Band { get; init; } = 0.15f; }

/// <summary>Camera metres: nearer than RoofFrom a bunker is drawn cut away, further its roof shows.</summary>
public sealed class BunkerLook { public float RoofFrom { get; init; } = 90; }

/// <summary>v0.1.1 (A3 note 20): panning with keys and the screen edge, in widths of the view a second (with Shift: Fast); PanSpeedStart: the menu's panning speed (%) at first.</summary>
public sealed class CameraLook { public float PanWidthsPerSecond { get; init; } = 0.65f; public float PanFastWidthsPerSecond { get; init; } = 1.3f; public float PanSpeedStart { get; init; } = 60; }

/// <summary>v0.1.1 (A3 note 18): least sizes (points) of marks on the small map: the ship, our buildings, found ore; the ship's rim (linear rgba).</summary>
public sealed class SmallMapLook { public float Size { get; init; } = 264; public float Ship { get; init; } = 9; public float Building { get; init; } = 3; public float Ore { get; init; } = 3.5f; /* v0.3.2 (playtest, item 3): 3.5 (was 3) */ public float[] ShipRim { get; init; } = [1, 1, 1, 0.9f];
    /// <summary>v0.1.8 (ui, item 26): the New Game picture's dry land is turned toward the colour of the planet's ground (sRGB hex) by this share; water keeps its blue. OreRim: the light ring
    /// round each ore dot there (linear rgba), so a blue iron field shows on a river and black coal on dark ground.</summary>
    public string PreviewGround { get; init; } = "#6e5064"; public float PreviewGroundShare { get; init; } = 0.6f; public float[] OreRim { get; init; } = [0.85f, 0.83f, 0.76f, 1];
    /// <summary>v0.3.2 (contract; v032-playtest, item 3): least half-sizes (points) of our units, our vehicles and known nests on the small map; the view box's two line widths (dark edge, white
    /// line); FightHalf: seconds of war in which a fight mark halves (item 7e).</summary>
    public float Unit { get; init; } = 2.6f; public float Vehicle { get; init; } = 3.4f; public float Nest { get; init; } = 4; public float[] View { get; init; } = [4.6f, 2.4f]; public float FightHalf { get; init; } = 20;
    /// <summary>v0.3.3 (contract; v033-playtest, P4): metres the small map shows round the view when a war opens; the closest its wheel goes (out to the whole planet);
    /// ViewShare (review): it never shows less than the camera's view width times this.</summary>
    public float Across { get; init; } = 4000; public float Nearest { get; init; } = 1000; public float ViewShare { get; init; } = 2; }

/// <summary>v0.1.1 (owed-window): cargo trucks sent together stand Gap metres apart, side by side across the way.</summary>
public sealed class TrucksLook { public float Gap { get; init; } = 9; }

/// <summary>v0.1.1 (A4): tiles and cost cards, in points. Tile: a build tile; TilePicture: its picture; CardPicture: the card's picture; CardWide: the card; RowIcon: an icon in a price row;
/// TopIcon: a good's icon on the top bar; Short: the colour of a number you can't pay (linear rgba).</summary>
public sealed class CardsLook
{
    public float Tile { get; init; } = 72; public float TilePicture { get; init; } = 56; public float CardPicture { get; init; } = 192; public float CardWide { get; init; } = 260;
    public float RowIcon { get; init; } = 16; public float TopIcon { get; init; } = 17; public float[] Short { get; init; } = [0.95f, 0.18f, 0.12f, 1];
    /// <summary>v0.1.1b (tutorial-run note 28): how much brighter the top bar's icons are drawn than the sheet's (1: as drawn), and the light plate behind each (its alpha), so dark goods stand apart.</summary>
    public float TopBright { get; init; } = 1.6f; public float TopPlate { get; init; } = 0.16f;
    /// <summary>v0.1.2 (ui-build W4): the card of what is in hand follows the pointer: Follow, points from the pointer to its corner (it flips to the other side at the window's edge);
    /// FollowPicture: its picture, smaller than a hover card's so it covers less ground.</summary>
    public float[] Follow { get; init; } = [22, 22]; public float FollowPicture { get; init; } = 128;
    /// <summary>v0.3.2 (contract; v032-playtest, item 5): past this view width (m) a building in hand also shows its tile picture at the cursor, GhostIcon points across.</summary>
    public float GhostIconFrom { get; init; } = 600; public float GhostIcon { get; init; } = 28;
}


/// <summary>v0.1.2 (ui-build W4; B13 gap 52): a good on the top bar pulses amber while it falls and less than Minutes of it are left; Pulse: seconds of one beat. No sound (no alarms).</summary>
public sealed class LowStockLook { public float Minutes { get; init; } = 5; public float Pulse { get; init; } = 1.2f; }

/// <summary>v0.1.2 (ui-build W4; B13 gap 53): the supply flow while Supply is open: faint lines from each building to where its goods go (linear rgba), thicker for more carriers
/// (Width, plus PerCarrier each, at most Widest), amber where they wait, red where cut.</summary>
public sealed class FlowLook
{
    public float[] Moving { get; init; } = [0.85f, 0.82f, 0.7f, 0.35f]; public float[] Waiting { get; init; } = [0.95f, 0.7f, 0.2f, 0.7f]; public float[] Cut { get; init; } = [0.95f, 0.2f, 0.12f, 0.75f];
    public float Width { get; init; } = 1.5f; public float PerCarrier { get; init; } = 0.4f; public float Widest { get; init; } = 5;
}

/// <summary>v0.1.2 (rtsui; B13 gap 42): how dark land is. Unseen: never seen; SeenBefore: seen once but watched by nobody now (0 none .. Unseen); Every: seconds between redraws of the shade.</summary>
public sealed class SightLook { public float Unseen { get; init; } = 0.72f; public float SeenBefore { get; init; } = 0.22f; public float Every { get; init; } = 0.5f; }

/// <summary>v0.1.2 (rtsui W4): the window's RTS pieces. Bar: health bar width and height (points) of units; v0.1.4 (note 3): BarGap: points between a bar and the rings above it, and between bars; Damaged: a building's
/// label says Damaged below this share (ANALYSIS issue 14); LabelStep: points between labels pushed apart (issue 13); LeaderDot: the dot's size at the end of a label's leader line;
/// LineGap: metres between squads lined up from one click; Compass: the compass's size (points); Spots: camera spots kept with the war.
/// v0.1.3 (#20): LeadReach: an order line is at most this share of the view's width long, ending at its target and fading toward the squad; LabelReach: points a squad's tag may move
/// off its men to find room (no further: it stays by them or is not drawn).</summary>
public sealed class RtsLook
{
    public float[] Bar { get; init; } = [34, 4]; public float BarGap { get; init; } = 3; public float Damaged { get; init; } = 0.97f; public float LabelStep { get; init; } = 20; public float LeaderDot { get; init; } = 4;
    public float LineGap { get; init; } = 6; public float Compass { get; init; } = 26; public float LeadReach { get; init; } = 0.45f; public float LabelReach { get; init; } = 40;
    /// <summary>v0.3.2 (contract): CompassGap: points between the small map's frame and the compass above it (v032-playtest, item 1); IdleEvery: seconds between the idle counts and the
    /// labourers' loads (v032-workers, G03).</summary>
    public float CompassGap { get; init; } = 6; public float IdleEvery { get; init; } = 0.25f;
    /// <summary>v0.3.2 (v032-workers, review): metres each way round the pointer that a click of the Mend box (a square dragged smaller than that) takes.</summary>
    public float MendClick { get; init; } = 4;
    /// <summary>v0.3.3 (contract; v033-playtest, P5): the number keys the landing's rifle squads and Engineers are put on (0: none), within so many seconds of the war's start, only on empty keys.</summary>
    public int LandingSquads { get; init; } = 1; public int LandingEngineers { get; init; } = 2; public float LandingWithin { get; init; } = 60;
}

/// <summary>v0.3.2 (contract; v032-orbit, G01): the call bar by the small map: a tile's side and the gap between tiles (points).</summary>
public sealed class CallsLook { public float Tile { get; init; } = 52; public float Gap { get; init; } = 6;
    /// <summary>v0.3.3 (contract; v033-panel, P2, P3): Cell: a call's column (the tile centred in it); Name, Price: the sizes of its name and price under the tile; Label: the "Calls (Y)" label's size;
    /// LitSeconds: seconds the lit bar waits for a pick before it goes out (0: never by time).</summary>
    public float Cell { get; init; } = 86; public float Name { get; init; } = 11; public float Price { get; init; } = 11; public float Label { get; init; } = 12; public float LitSeconds { get; init; } = 6;
    /// <summary>v0.3.10 (v0310-hand): Row, RowWide: one line of the row beside the tiles (the loads; land and ropes); Standing: alpha of what aircraft were told, on the ground and the maps; NoteSeconds: how long the reason stands
    /// over a line that was flown for nothing.</summary>
    public float Row { get; init; } = 24; public float RowWide { get; init; } = 160; public float Standing { get; init; } = 0.45f; public float NoteSeconds { get; init; } = 5; }

/// <summary>v0.3.10 (v0310-hand): a hangar. Row, Craft, Mark, Health: a bay's row in the panel, the aircraft's picture, the sign of what is going on, the line of its health (points high); Lot: alpha of the outline of the apron and
/// lane a hangar in hand will have.</summary>
public sealed class HangarLook { public float Row { get; init; } = 50; public float Craft { get; init; } = 38; public float Mark { get; init; } = 17; public float Health { get; init; } = 3; public float Lot { get; init; } = 0.45f; }

/// <summary>v0.3.10 (v0310-hand): an aircraft in hand. Grab: the mouse this near its hull is on it (points), Hull: half its width (m); Near: with nobody else under the mouse, this near its middle (points). Edge: the mouse this
/// near its circle's edge or its route's end takes it (m). Ring: the least ring round it (points). Answer: seconds the rules have to move a circle or a route before "No room there" is said. Picture, Bar: its picture and its
/// health in the panel (points). By hand: Ask, seconds to wait for the host's answer; Back, Up: how far behind and above it the second view stands (m); Cross: a stroke of the gun's cross (points).</summary>
public sealed class CraftHandLook
{
    public float Grab { get; init; } = 7; public float Hull { get; init; } = 1.6f; public float Near { get; init; } = 16; public float Edge { get; init; } = 2.5f; public float Ring { get; init; } = 15; public float Answer { get; init; } = 2;
    public float Picture { get; init; } = 40; public float Bar { get; init; } = 5; public float Ask { get; init; } = 2; public float Back { get; init; } = 17; public float Up { get; init; } = 4; public float Cross { get; init; } = 9;
}

/// <summary>v0.3.10 (v0310-hand): a sergeant's request, one line over the small map. Words, Small: its letters; Pad: between its parts; Look, Send: its two buttons; Line: the line of the time it has left (points); Widest: longer words
/// are written smaller. Near: a building this near names the place (m), else it is told from the ship. View: how wide the view is at least and at most after Look (m). Speed: nothing is shown in a faster game than this. Answer:
/// seconds the rules have to answer Send.</summary>
public sealed class RadioLook
{
    public float Words { get; init; } = 15; public float Small { get; init; } = 13; public float Pad { get; init; } = 7; public float Look { get; init; } = 58; public float Send { get; init; } = 78; public float Line { get; init; } = 2; public float Widest { get; init; } = 466;
    public float Near { get; init; } = 60; public float[] View { get; init; } = [120, 400]; public float Speed { get; init; } = 8; public float Answer { get; init; } = 2;
}

/// <summary>v0.3.3 (contract; v033-playtest, P1 + H11): the New Game page's ready-made war shapes, in order (data/interface.json newGame.presets).</summary>
public sealed class NewGameLook { public NewGamePreset[] Presets { get; init; } = []; }
/// <summary>One preset: its name on the button and the page's values it sets (null: the game's own value). Size: a planet.json size name; Apart: km between the ship and the Hive (0: any);
/// Common, Rich, Pool, Stock: %; Squads, Bugs: counts; Colonies: -1 the planet's own; Bold: the Hive's boldness %; Sides: the "Both sides" values by their id (% or the number itself).</summary>
public sealed class NewGamePreset
{
    public string Name { get; init; } = ""; public string Size { get; init; } = "standard"; public float Apart { get; init; }
    public float? Common { get; init; } public float? Rich { get; init; } public float? Pool { get; init; } public float? Stock { get; init; } public float? Squads { get; init; } public float? Bugs { get; init; }
    public float? Colonies { get; init; } public float? Bold { get; init; } public Dictionary<string, float> Sides { get; init; } = [];
}

/// <summary>v0.3.3 (contract; v033-panel, H10): the Make bar at the top left, in points: Tile, Gap between tiles, Split between the ship's tiles and the gun works', Left and Top from the
/// window's corner (under the top bar), Count: the waiting number's size, Progress: the progress line's height, MostShare: most of the window's width before a second line.</summary>
public sealed class MakeBarLook
{
    public float Tile { get; init; } = 40; public float Gap { get; init; } = 4; public float Split { get; init; } = 12; public float Left { get; init; } = 8; public float Top { get; init; } = 6;
    public float Count { get; init; } = 12; public float Progress { get; init; } = 3; public float MostShare { get; init; } = 0.45f;
}

/// <summary>v0.3.3 (contract; v033-panel, H05): the command panel's switch rows: SwitchIcon, a switch's icon as a share of the row; SwitchLine, the hairline's alpha.</summary>
public sealed class CommandPanelLook { public float SwitchIcon { get; init; } = 0.6f; public float SwitchLine { get; init; } = 0.15f; }

/// <summary>v0.3.3 (contract; v033-ages, H02): the ages' labels (Age 1 .. Age 4; the owner may name them), the research tree's heading band (points), a step card's frame (times the border).</summary>
public sealed class AgesLook { public string[] Names { get; init; } = ["Age 1", "Age 2", "Age 3", "Age 4"]; public float HeadingTall { get; init; } = 30; public float StepBorder { get; init; } = 2; }
/// <summary>v0.3.4 (v034-hand, B18): the reach rings with a building in hand. Ghost: the ring's alpha on the ghost itself; Owned: on every one of that kind already ours; Width: points;
/// Dashes: in a dashed ring (a sky gun's); Least: a gun's least range (dashed, inside its reach) at this share of the ring's alpha.</summary>
public sealed class RingsLook { public float Ghost { get; init; } = 0.55f; public float Owned { get; init; } = 0.22f; public float Width { get; init; } = 1.5f; public int Dashes { get; init; } = 48; public float Least { get; init; } = 0.7f; }

/// <summary>v0.3.10 (comments-bubble): the bubble a man's words stand in. Least: its narrowest (points); Pad: beside the words; Tall: its height, times the letters'. Tail, Aside: how far over his head it
/// stands, and how far up and to the side in its other two places, as shares of planet.json look.comments.reach; TailWide, TailLine: the tail's root and strokes. Under: how much is left of it under
/// the mouse. Clear: points a new one keeps clear of everything. Sight: no bubble this near a sight by hand (wide, high). Size, reach and the times are in look.comments.</summary>
public sealed class SpeechLook
{
    public float Least { get; init; } = 60; public float Pad { get; init; } = 11; public float Tall { get; init; } = 1.55f; public float Tail { get; init; } = 0.3f; public float Aside { get; init; } = 0.5f;
    public float TailWide { get; init; } = 8; public float TailLine { get; init; } = 2; public float Under { get; init; } = 0.33f; public float Clear { get; init; } = 3; public float[] Sight { get; init; } = [240, 160];
}

/// <summary>v0.3.10 (v0310-hand): the airstrip on the window. Turn: degrees a drawn strip turns by. Asks: questions about where it may lie, a second. Grab: metres round an end in which a press takes hold of it. Plank,
/// PlankGap, PlankThick: the ghost's planks (m). Planned: alpha of the outline of what is ordered and not begun. Chosen: of the one in hand. Ends: of the clear air wanted before an end. Line: points wide. Bar: the
/// panel's bar, points high. Map, BigMap: least width of a strip on the small and the big map (points).</summary>
public sealed class AirstripLook
{
    public float Turn { get; init; } = 1; public float Asks { get; init; } = 8; public float Grab { get; init; } = 14; public float Plank { get; init; } = 2.5f; public float PlankGap { get; init; } = 0.3f; public float PlankThick { get; init; } = 0.14f;
    public float Planned { get; init; } = 0.4f; public float Chosen { get; init; } = 0.85f; public float Ends { get; init; } = 0.4f; public float Line { get; init; } = 2; public float Bar { get; init; } = 26; public float Map { get; init; } = 2.4f; public float BigMap { get; init; } = 4;
}
