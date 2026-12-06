namespace Dirtside.Play;

/// <summary>
/// Which key does what (docs/CONTROLS.md 1 and 2). Parts ask for the deed, never for a letter: input.Take(c.Map["attack"]). Two layouts; what the player changed is kept in the settings.
/// The build bar's letters win while <see cref="PlayContext.BarOpen"/> is set: the part that commands then takes no letters.
/// </summary>
public sealed class KeyMap
{
    /// <summary>The deed, what it says in the menu, its key in Classic, its key with the WASD camera.</summary>
    public static readonly (string Deed, string Says, string Classic, string Wasd)[] All =
    [
        ("move", "Move there", "M", "M"), ("attack", "Attack-move", "A", "R"), ("stop", "Stop", "S", "Y"), ("hold", "Hold here", "H", "H"), ("holdfire", "Hold fire, on or off", "F", "F"), ("patrol", "Patrol", "P", "P"), ("back", "Fall back", "O", "O"),
        ("artillery", "Artillery", "G", "G"), ("build", "Build, or make", "B", "B"), ("line", "Formation: line", "Z", "Z"), ("loose", "Formation: loose", "X", "X"), ("column", "Formation: column", "C", "C"), ("ring", "Formation: ring", "V", "V"),
        ("idle.engineers", "Next idle Engineers", "Period", "Period"), ("idle.squad", "Next idle squad", "Comma", "Comma"), ("next", "Next kind in the selection", "Tab", "Tab"), ("map", "The whole map", "L", "L"), ("alarm", "Last alarm", "Home", "Home"), ("ship", "Headquarters", "Backspace", "Backspace"),
        ("join", "Join selected squads into one", "J", "J"), ("part", "Split a joined squad", "K", "K"),
        // Build 4 (the owner, 5 December 2026): T cycles direct control (first person, over the shoulder, back to commanding); I opens the research tree; F10 hides the interface.
        ("direct", "Direct control: first person, again over the shoulder, again back", "T", "T"), ("research", "Research tree", "I", "I"), ("hide", "Hide the interface", "F10", "F10"),
        // Build 5 (C0, item 11): the take-up tool is Deconstruct, on its own key. The rest of Build 5's keys are mouse and modifier gestures (CONTROLS.md 1d): Ctrl+number on men, Ctrl+click,
        // double left-click follows, double right-click forces, R / Shift+R turn a ghost, Shift+C while sprinting slides, the Sower's Space and held left.
        ("deconstruct", "Deconstruct: drag a square", "U", "U"),
    ];
    /// <summary>Keys the game uses outside this list, which no deed may take: the camera, menu, pause, speed, saves, panels. Camera letters only in the layout that uses them.</summary>
    public static IEnumerable<string> Reserved(bool wasd) => wasd
        ? ["Escape", "Space", "F1", "F2", "F9", "F11", "F12", "Equal", "Minus", "E", "Q", "W", "A", "S", "D"]
        : ["Escape", "Space", "F1", "F2", "F9", "F11", "F12", "Equal", "Minus", "E", "Q"];
    /// <summary>Inside direct control its own keys win over every deed (CONTROLS.md): W A S D, mouse, Shift sprint, C crouch, Z prone, R reload, G grenade, Space vault,
    /// 1-9 men, middle click orders the squad, Esc or the third T leaves. Precedence: direct control first, then hide mode, the build bar, the hands, the menu.</summary>
    public static readonly string[] DirectKeys = ["W", "A", "S", "D", "C", "Z", "R", "G", "Space", "1", "2", "3", "4", "5", "6", "7", "8", "9", "Escape"];
    private readonly Dictionary<string, string> _now = [];
    public bool Wasd { get; private set; }
    /// <summary>The deeds the player has given another key.</summary>
    public Dictionary<string, string> Changed { get; } = [];
    public KeyMap(bool wasd = false, Dictionary<string, string>? changed = null) => Use(wasd, changed);

    public void Use(bool wasd, Dictionary<string, string>? changed = null) { Wasd = wasd; if (changed is not null && !ReferenceEquals(changed, Changed)) { Changed.Clear(); foreach (var (d, k) in changed) Changed[d] = k; } foreach (var a in All) _now[a.Deed] = Changed.TryGetValue(a.Deed, out var k) ? k : wasd ? a.Wasd : a.Classic; }
    public string this[string deed] => _now[deed];
    /// <summary>Who has a key already, or null.</summary>
    public string? TakenBy(string key) { foreach (var (d, k) in _now) if (k == key) return d; return null; }
    /// <summary>Before the war has begun, an order that would begin it needs the button held for one second. Kept with the keys ("option.hold": "off").</summary>
    public bool HoldToStart => !Changed.TryGetValue("option.hold", out var v) || v != "off";
    /// <summary>A right-drag with one squad always points the way they look (Company of Heroes), never draws a line ("option.drag": "points").</summary>
    public bool DragPoints => Changed.TryGetValue("option.drag", out var v) && v == "points";
    /// <summary>Badges by the pointer: the door, the cover shield, the meeting-point flag ("option.hints": "off" hides them). Kept with the keys.</summary>
    public bool Hints => !Changed.TryGetValue("option.hints", out var v) || v != "off";
    /// <summary>How a key is written for the player: "." for Period.</summary>
    public static string Shown(string key) => key switch { "Period" => ".", "Comma" => ",", "Semicolon" => ";", "Slash" => "/", "Apostrophe" => "'", "LeftBracket" => "[", "RightBracket" => "]", "Backslash" => "\\", "GraveAccent" => "`", _ => key };
    /// <summary>The key's name from a typed letter, or null.</summary>
    public static string? FromTyped(string typed) { if (typed.Length != 1) return null; var c = char.ToUpperInvariant(typed[0]); if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') return c.ToString(); return c switch { '.' => "Period", ',' => "Comma", ';' => "Semicolon", '/' => "Slash", '\'' => "Apostrophe", '[' => "LeftBracket", ']' => "RightBracket", '`' => "GraveAccent", _ => null }; }
}
