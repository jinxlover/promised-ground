using System.Numerics;
using Dirtside.Live;
using Dirtside.Scene;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// One share of the playable game: the menu, the commands, the settings... Every non-abstract class with a public constructor
/// taking a <see cref="PlayContext"/> is found and made by itself: nobody edits a shared list. Made anew with every battle.
/// </summary>
public interface IPlayPart : IDisposable
{
    string Name { get; }
    /// <summary>Lower goes first (default 100), for input and for drawing.</summary>
    int Order => 100;
    /// <summary>Once a frame, before the picture, between steps of the rules. Take what you use out of the input.</summary>
    void Update(PlayContext c, PlayInput input);
    /// <summary>Once a frame, after the picture: panels, words, lines on the ground.</summary>
    void Draw(PlayContext c, IUi ui);
    /// <summary>After each step of the rules, like <see cref="ILivePart.OnTick"/>.</summary>
    void OnTick(PlayContext c) { }
}

/// <summary>Build 4: how a body is driven by hand. First: through his eyes (a vehicle: the gunner's sight). Shoulder: over the shoulder (a vehicle: the chase camera). Aim: the howitzer tank's top-down aim view.</summary>
public enum DirectView : byte { None, First, Shoulder, Aim }

public sealed class PlayContext
{
    /// <summary>The picture. It is made anew when the player changes the graphics: ask for it here each time, don't keep it.</summary>
    public required LiveContext Live { get; set; }
    public required ICommanded Battle { get; init; }
    /// <summary>The war, or null in a plain battle. A part that is only for wars does nothing when this is null.</summary>
    public IWar? War => Battle is IWar { AtWar: true } w ? w : null;
    /// <summary>v0.2.1: the side the person plays ("mine" everywhere on the screen): the bugs in a war played as the bugs, else the humans. Read each time; it costs nothing.</summary>
    public Side Me => Battle is ISideWar s ? s.PlayerSide : Side.Humans;
    /// <summary>v0.2.1: a war the person plays as the bugs. The humans' own parts (trucks, crates, kits, direct control...) stand down in it.</summary>
    public bool BugsPlayed => War is not null && Me == Side.Bugs;
    /// <summary>v0.2.1: the Hive's choices are the person's (a war played as the bugs, or the developer's "Command the bugs too").</summary>
    public bool HivePlayed => Battle is ISideWar { HivePlayed: true };
    public required OrbitCamera Camera { get; init; }
    /// <summary>0 = paused, otherwise how fast: 0.25, 0.5, 1, 2, 4.</summary>
    public float Speed { get; set; } = 1;
    /// <summary>v0.1.1 (A3 note 22): asks for 1x (the tutorial, when a step ends). PlayApp clears it: above 1x the speed and the speed a pause returns to become 1x.</summary>
    public bool SlowDown { get; set; }
    /// <summary>Seconds of battle so far.</summary>
    public double Time { get; set; }
    // Places on the window are in points everywhere: PlayInput.Mouse, Ground, Pick and IUi all mean the same by (x, y).
    /// <summary>The map point under a place on the window, or null (sky, or over a panel).</summary>
    public required Func<Vector2, Vector2?> Ground { get; init; }
    /// <summary>The living body nearest to a place on the window within that many points: its <see cref="BodyView.Id"/>, or -1.</summary>
    public required Func<Vector2, float, int> Pick { get; init; }
    /// <summary>Ends this battle and begins another at the end of the frame.</summary>
    public required Action<PlaySetup> Begin { get; init; }
    public required PlaySetup Setup { get; init; }
    public required Action Quit { get; init; }
    /// <summary>The groups the player has in hand, kept by the part that selects them.</summary>
    public IReadOnlyCollection<int> Chosen { get; set; } = [];
    /// <summary>Build 5 (gaps; item 24): a loose man in hand (a body Id), or -1. T takes him (not some other man of his squad).</summary>
    public int ChosenMan { get; set; } = -1;
    /// <summary>The building the player has in hand (<see cref="BuildingNow.Number"/>), or -1. Choosing groups lets go of it, choosing it lets go of the groups. Whoever selects keeps it.</summary>
    public int ChosenBuilding { get; set; } = -1;
    /// <summary>What the player is about to build (<see cref="BuildingInfo.Number"/>), or -1. The build bar sets it; while it is set, the mouse on the ground belongs to the build bar.</summary>
    public int Planning { get; set; } = -1;
    /// <summary>The build bar, or a headquarters' bar, has its letters on the keys: whoever commands troops takes no letters now. The bar sets it, every frame.</summary>
    public bool BarOpen { get; set; }
    /// <summary>v0.3.4 (v034-hand, B29): one of our making buildings is alone in hand (no men), so the twelve build letters make by tile (WarPanels takes them, Order 55). T (first person)
    /// and R over an outline yield to them. WarPanels sets it every frame.</summary>
    public bool MakeLetters { get; set; }
    /// <summary>Build 4, direct control: how the player drives a body by hand now (T cycles it), and the body's Id (-1: nobody). While it is not None its own keys win
    /// (KeyMap.Direct as the player set them, mouse, middle click, Esc; v0.1.1: no 1-9). The direct-control part keeps it.</summary>
    public DirectView Direct { get; set; }
    public int DirectBody { get; set; } = -1;
    /// <summary>Build 5 (item 4; select W1): whose Build menu the command panel stands for, set by the commands each frame: "engineers", "plough", "workers", "squad" (a rifle squad's
    /// own list, v0.3.3: opened with the trench line in hand), or "" (nobody in hand builds). PanelAsks: the panel's Build or Deconstruct button was pressed ("build", "deconstruct"); the
    /// build bar takes it and clears it.</summary>
    public string Builder { get; set; } = ""; public string PanelAsks { get; set; } = "";
    /// <summary>v0.3.3 (v033-panel, H10): takes one of our buildings into the hand from outside the commands (the Make bar's gun works tiles): whatever was in hand is let go, the
    /// camera stays. Set by the commands (Commands.cs); null in the checks.</summary>
    public Action<int>? TakeBuilding { get; set; }
    /// <summary>Words over things on the land: say them here, never with IUi.Word, and no two ever overlap.</summary>
    public Labels Labels { get; init; } = new();
    /// <summary>What the player has done, by name. Whoever carries out something the player did says so.</summary>
    public Deeds Deeds { get; init; } = new();
    /// <summary>Which key does what.</summary>
    public KeyMap Map { get; init; } = new();
    /// <summary>What our side knows of the planet. Null in a plain battle.</summary>
    public WarSight? Sight { get; set; }
    /// <summary>The signs that stand for bodies and buildings when the view is too wide to see them. Null in a plain battle.</summary>
    public IMarks? Marks { get; set; }
    /// <summary>Sends who is chosen to a place on the map, as a right click on the ground there would. False: nobody can be sent. Kept by the part that commands.</summary>
    public Func<Vector2, PlayInput, bool>? Send { get; set; }
    /// <summary>The whole map lies over the land: nothing that belongs to the ground is drawn.</summary>
    public bool MapOpen { get; set; }
    /// <summary>The map point in the middle of the view.</summary>
    public Vector2 At => new((float)(Camera.Focus.X + Live.OriginX), (float)(Camera.Focus.Z + Live.OriginZ));
    /// <summary>The corners of what is seen on the map, clockwise from the top left, no further out than so many metres.</summary>
    public Action<Vector2[], float> Corners { get; init; } = (_, _) => { };
    /// <summary>The camera glides to a place; width 0: as far off as now.</summary>
    public Action<Vector2, float> Go { get; init; } = (_, _) => { };
    /// <summary>v0.1.1 (A3 note 17): the camera is there at once (the small map's click); width 0: as far off as now. It ends following, a glide and a hold, as Home does.</summary>
    public Action<Vector2, float> Jump { get; init; } = (_, _) => { };
    /// <summary>Measurements, the recording and problem reports, for the developer panel.</summary>
    public PlayWatch Watch { get; init; } = new();

    // ---- v0.1.2 (rtsui)
    /// <summary>B13 gap 25 (the selection part): every building of one kind in hand after a Ctrl+click on one of ours (their Numbers, <see cref="ChosenBuilding"/> first). Empty, or only
    /// the chosen building, when one is in hand. The panel applies recipe, Stop production, meeting point and Deconstruct to all of them (uibuild); the commands keep the list.</summary>
    public List<int> ChosenBuildings { get; } = new(64);
    /// <summary>The player's settings of this frame (PlayApp sets it): edge panning, look and zoom speed, the small map's size and layers. Null in the checks.</summary>
    public PlaySettings? Prefs { get; set; }
    /// <summary>B13 gap 16: an order key (Move, Attack-move, Patrol...) is armed and waits for a click: a left click on the small map gives it there. The commands set it each frame.</summary>
    public bool Armed { get; set; }
    /// <summary>B13 gap 41: the player changed the map's layers or the small map's size (WarMap asks; PlayApp keeps it in the settings). Null: nothing to keep.</summary>
    public Action<PlaySettings>? Remember { get; set; }
    /// <summary>The player's hand on the camera (PlayApp sets it): Reset view from the compass, the camera spots' turn. Null in the checks.</summary>
    public PlayCamera? Hand { get; set; }
    /// <summary>What the man under the mouse is doing, in a few words (HoverLabel); "" when the mouse is on none of ours. The hint line shows it.</summary>
    public string HoverJob { get; set; } = "";
    /// <summary>v0.1.8 (ui, item 7): a hole's "Digging in, N%" label shows under the mouse (WarBar sets it in each Update), so the digger under it says nothing more.</summary>
    public bool DigLabel { get; set; }
    /// <summary>v0.1.8 (round 2, item 3): whether a group's tag is drawn this frame (in hand, or under the mouse or the strip's card); the commands give it. A man of that
    /// group under the mouse says nothing more: its tag says what they do.</summary>
    public Func<int, bool>? Tagged { get; set; }
    /// <summary>v0.1.8 (ui, item 13): the research tree is open (WarPanels sets it); the small map stays out of its way.</summary>
    public bool ResearchOpen { get; set; }
    /// <summary>B13 gap 32: the number key a group is saved on (1-9, 0), or -1; the commands give it, the map's signs write it.</summary>
    public Func<int, int>? KeyOf { get; set; }
    // ---- v0.3.2 (contract, E:/Dirtside-data/v032-prep/contract.md). Each set by the track named; until then nothing reads them.
    /// <summary>v032-playtest (item 2): a tool that takes a left click on the small map (the building panel's armed Meeting point): WarMap gives it the map point; true: used. Null: none armed.</summary>
    public Func<Vector2, bool>? MapPoint { get; set; }
    /// <summary>v032-workers (G02): the labourers in hand (body Ids, the first HandsN), copied by the commands each frame they change.</summary>
    public int[] Hands { get; } = new int[240];
    public int HandsN { get; set; }
}

/// <summary>The signs on the land that can be clicked and boxed like what they stand for.</summary>
public interface IMarks
{
    /// <summary>The groups the sign under a place on the window stands for are added to the list; building: its <see cref="BuildingNow.Number"/> if it is one building of ours, else -1. False: there is no sign there.</summary>
    bool Under(Vector2 at, List<int> groups, out int building);
    /// <summary>All our groups whose signs lie in a box on the window.</summary>
    void Within(Vector2 a, Vector2 b, List<int> groups);
    /// <summary>v0.1.3 (orders, #3): the transports (body Ids, no group's) the sign under a place on the window stands for are added to the list; how many.</summary>
    int TrucksUnder(Vector2 at, List<int> bodies) => 0;
    /// <summary>v0.3.10 (v0310-hand): the Number of our aircraft whose sign stands under a place on the window, 0 none. Whoever draws those signs answers it (picture, issue 89).</summary>
    int CraftUnder(Vector2 at) => 0;
}

/// <summary>What a new battle is made from. Data: a folder of changed battle files, or null for the game's own.</summary>
public sealed record PlaySetup(ulong Seed = 7, int Bugs = 3000, int Men = 300, string? Data = null)
{
    /// <summary>A problem report (or recording) to play instead of a battle of one's own.</summary>
    public string? Replay { get; init; }
    /// <summary>A war instead of a battle: then Bugs and Men above don't count.</summary>
    public WarSetup? War { get; init; }
    /// <summary>A save to go on with instead of a new war. The running war's own setup doesn't have it: "Again" means from the beginning.</summary>
    public string? Save { get; init; }
    /// <summary>v0.1.5: the menu's Spectate battle (data/spectate.json) instead: nobody plays it; Seed, Bugs, Men and Data above don't count.</summary>
    public bool Spectate { get; init; }
    /// <summary>v0.3: an online war (Net/OnlineWar.cs): this PC's role and side, the opponent and the match connection. Made only by <see cref="Net.OnlineStart.Setup"/>, with Data
    /// null and the agreed war. A kind of war, as Spectate is: the window turns off what an online war doesn't have (plan 2.5).</summary>
    public Net.OnlineStart? Online { get; init; }
}

/// <summary>This frame's hands. Whoever uses something clears it, so the next part doesn't use it too. Keys by name: "G", "Space", "F1", "1".</summary>
public sealed class PlayInput
{
    public Vector2 Mouse, MouseMoved; public float Wheel, Dt; public bool Shift, Ctrl, Alt;
    public bool LeftDown, LeftPressed, LeftReleased, RightDown, RightPressed, RightReleased, MiddleDown;
    public readonly List<string> Pressed = []; public readonly HashSet<string> Held = [];
    /// <summary>The mouse is over a panel: nothing on the ground should answer.</summary>
    public bool OverPanel;
    /// <summary>v0.3.3 (v033-panel, review 2): a mouse button went down this frame. Set by the hands and never cleared by whoever uses the click, so a part that only needs to know
    /// a click happened (the lit call bar going out) still sees one an earlier part has taken.</summary>
    public bool Clicked;
    /// <summary>v0.3.10 (v0310-hand): another program came in front since the last frame, so the buttons came up by themselves: whoever was drawing a line drops it and gives nothing.</summary>
    public bool Lost;
    /// <summary>v0.3.10: the left button is up and nobody let it go: a key blanked the hands (F10) or put another tool in them, or another program came in front. Only <see cref="LeftReleased"/> is a release; whoever is
    /// in the middle of a drag when this is true drops it and orders nothing.</summary>
    public bool LeftGone => Lost || !LeftDown && !LeftReleased;
    public bool Take(string key) => Pressed.Remove(key);
}

/// <summary>Words, buttons, sliders and lines, asked for anew each frame. Sizes in points that grow with the window. Colours: linear RGB and alpha.</summary>
public interface IUi
{
    Vector2 Size { get; }
    /// <summary>A panel that can be dragged by its title, folded and scrolled. Everything until EndPanel goes in it, top to bottom. Returns false when folded.</summary>
    bool Panel(string id, string title, Vector2 at, Vector2 size, bool movable = true);
    void EndPanel();
    void Text(string text, Vector4? colour = null, float size = 15);
    /// <summary>The next button, toggle, row of tabs or slider has this name, for the tutorial (docs/CONTRACTS.md).</summary>
    void Call(string name) { }
    /// <summary>The same for something that isn't a button.</summary>
    void Call(string name, Vector2 at, Vector2 size) { }
    /// <summary>A tip for something that isn't a button: shown with the usual delay while the mouse rests on that box.</summary>
    void Hint(Vector2 at, Vector2 size, string text) { }
    bool Button(string text, float width = 0);
    /// <summary>Off: why it can't be pressed now (it is grey and says so under the mouse), or null for an ordinary button.</summary>
    bool Button(string text, float width, string? off) { if (off is null) return Button(text, width); Text(text, new Vector4(0.36f, 0.34f, 0.30f, 1), 15); return false; }
    bool Toggle(string text, ref bool on);
    /// <summary>A toggle whose words are orange while it is on: for things that change the game.</summary>
    bool Cheat(string text, ref bool on) => Toggle(text, ref on);
    /// <summary>Drag, or click the number and type it. True when changed.</summary>
    bool Slider(string id, string text, ref float value, float least, float most, string format = "0.##", string? tip = null);
    /// <summary>A slider for a number that has a usual value: a mark shows it, a changed one is orange with a small arrow back. True when changed.</summary>
    bool SliderOwn(string id, string text, ref float value, float own, float least, float most, string format = "0.##", string? tip = null)
    {
        var back = false; if (value != own) { back = Button("<", 24); SameLine(); } var moved = Slider(id, text, ref value, least, most, format, tip); if (back) value = own; return moved || back;
    }
    bool Tabs(string id, ref int chosen, params ReadOnlySpan<string> names);
    bool TextBox(string id, ref string text, float width = 0);
    /// <summary>v0.3 (online; mp-lobby answers it in Ui): a chat box. True when Enter is pressed with text in it: the caller sends the text and clears it, and the box stays open.
    /// At most <paramref name="most"/> letters, and only letters chat keeps (Net.Wire.ChatChar). Default: an ordinary text box that never sends.</summary>
    bool ChatBox(string id, ref string text, float width, int most) { TextBox(id, ref text, width); return false; }
    /// <summary>v0.3 (mp-lobby answers it in Ui): a button known by its own id, not its words, so a press held across frames stays on it when rows reorder (the lobby's players).
    /// Off as <see cref="Button(string, float, string?)"/>. Default: the ordinary button.</summary>
    bool IdButton(string id, string text, float width = 0, string? off = null) => Button(text, width, off);
    /// <summary>v0.3 (mp-lobby answers it in Ui): the panel now open keeps its scroll at the bottom while it was there, so new lines show and a player who scrolled up to read
    /// stays put. Call right after Panel. Default: nothing.</summary>
    void StickToEnd() { }
    void SameLine(); void Space(float points = 8);
    // Anywhere on the window, not in a panel.
    void TextAt(Vector2 at, string text, Vector4 colour, float size = 15, bool middle = false);
    void Box(Vector2 at, Vector2 size, Vector4 colour, float round = 0);
    void Line2(Vector2 a, Vector2 b, Vector4 colour, float width = 2);
    /// <summary>A piece of the land's map (part: left, top, right, bottom of it, 0..1). unseen: how dark the land is that nobody has seen.</summary>
    /// <summary>Every frame: the land that <see cref="Land"/> shows, and what of it has been seen if that changed.</summary>
    void SetLand(Ground.LandMap? map, byte[]? seen) { }
    void Land(Vector2 at, Vector2 size, Vector4 part, float unseen = 1) { }
    // On the ground, in map metres, following its shape and hidden by nothing.
    void Line(Vector2 a, Vector2 b, Vector4 colour, float width = 2);
    /// <summary>part 0..1 of a ring, for things that fill.</summary>
    void Ring(Vector2 middle, float radius, Vector4 colour, float width = 2, float part = 1);
    /// <summary>v0.3.4 (v034-hand, B18): a ring of so many dashes on the ground (a sky gun's reach, a least range). Made of <see cref="Line"/> pieces.</summary>
    void DashedRing(Vector2 middle, float radius, Vector4 colour, float width = 2, int dashes = 48)
    {
        if (radius <= 0 || dashes < 2) return; var step = MathF.Tau / dashes;
        for (var i = 0; i < dashes; i++) { var a = i * step; var b = a + step * 0.5f; Line(middle + radius * new Vector2(MathF.Sin(a), MathF.Cos(a)), middle + radius * new Vector2(MathF.Sin(b), MathF.Cos(b)), colour, width); }
    }
    /// <summary>v0.3.4 (v034-hand, B18): what a gun or a beam with an arc covers: its two edges from the middle and the arc between them, turned to face yaw (radians, as BuildingNow.Yaw);
    /// half: radians either side of the front. Made of <see cref="Line"/> pieces.</summary>
    void Fan(Vector2 middle, float yaw, float half, float radius, Vector4 colour, float width = 2)
    {
        if (radius <= 0 || half <= 0) return; var n = Math.Clamp((int)(half * 24), 4, 64); Vector2 At(float a) => middle + radius * new Vector2(MathF.Sin(a), MathF.Cos(a));
        Line(middle, At(yaw - half), colour, width); Line(middle, At(yaw + half), colour, width); var was = At(yaw - half); for (var i = 1; i <= n; i++) { var p = At(yaw - half + 2 * half * i / n); Line(was, p, colour, width); was = p; }
    }
    void Word(Vector2 map, float lift, string text, Vector4 colour, float size = 14);
    /// <summary>A plain stand-in of a man standing there: a see-through upright block this tall (metres), with a nose the way he faces. For the ghosts.</summary>
    void Figure(Vector2 at, float yaw, float tall, Vector4 colour) { }

    // ---- v0.1.1 (A4, C0; the icons track draws them in Ui.cs). Each has a word fallback here, so a stand-in UI, or a missing sheet, shows words.
    /// <summary>A picture from the icon sheet ("good.iron", "order.move", "card.make.squad") anywhere on the window, size points square. False: no picture, the short word was written instead.</summary>
    bool Icon(string name, Vector2 at, float size, Vector4? tint = null) { TextAt(at, Fallback.Word(name), tint ?? new Vector4(0.86f, 0.82f, 0.72f, 1), MathF.Max(10, size * 0.6f)); return false; }
    /// <summary>A price in the open panel: each good above 0 with its icon and number; a number is red while fewer than that are in store (have: what is in store, null: not asked).</summary>
    void Price(Cost cost, float size = 14, Func<Good, int>? have = null) => Text(Fallback.Price(cost), null, size);
    /// <summary>A clickable tile in the open panel: the card picture small, the name under it. Off: why it can't be pressed now (grey). True when clicked.</summary>
    bool Tile(string picture, string label, float width, string? off = null) => Button(label, width, off);
    /// <summary>A cost card in the open panel: its picture, name, price and seconds, and a line of what it is.</summary>
    void Card(string picture, string title, string means, Cost cost, float seconds, Func<Good, int>? have = null)
    {
        Text(title, null, 16); if (means != "") Text(means, new Vector4(0.62f, 0.60f, 0.55f, 1), 13); Price(cost, 14, have); if (seconds > 0) Text($"{seconds:0} s", new Vector4(0.62f, 0.60f, 0.55f, 1), 13);
    }
    /// <summary>v0.1.1 (keys W1): a clickable picture of keyboard keys in the open panel, rows of key caps ("Up" / "Left", "Down", "Right" draw arrows), lit while chosen. Name: what it is
    /// called for the tutorial and the smoke test; the word fallback is a button of that name. True when clicked.</summary>
    bool Keycaps(string name, string[] top, string[] bottom, bool lit) => Button(name);
}

/// <summary>v0.1.1: the words <see cref="IUi"/> falls back to where it has no picture.</summary>
public static class Fallback
{
    /// <summary>"good.iron_ore" is "iron ore", "order.move" is "move": the last part of a picture's name, in words.</summary>
    public static string Word(string name) { var dot = name.LastIndexOf('.'); return (dot >= 0 ? name[(dot + 1)..] : name).Replace('_', ' '); }
    /// <summary>"20 iron, 5 copper"; "free" when nothing is above 0.</summary>
    public static string Price(Cost cost)
    {
        var s = ""; for (var g = Good.Cartridges; g <= Good.Stone /* v0.3.4 (v034-stores) */; g++) if (cost[g] > 0) s += $"{(s == "" ? "" : ", ")}{cost[g]} {GoodWord(g)}"; return s == "" ? "free" : s;
    }
    /// <summary>A good in words, as in prices.</summary>
    public static string GoodWord(Good g) => g switch { Good.IronOre => "iron ore", Good.Howitzer => "howitzers", Good.Mortar => "mortars", Good.Cartridges => "ammunition", _ => g.ToString().ToLowerInvariant() };
}