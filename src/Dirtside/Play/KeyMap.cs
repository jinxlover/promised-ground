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
        // v0.1.1 (item 8): plain names. Deed ids unchanged; Home is the Headquarters (A3.2), Backspace is free.
        ("move", "Move", "M", "M"), ("attack", "Attack-move", "A", "R"), ("stop", "Stop", "S", "Y"), ("hold", "Hold", "H", "H"), ("holdfire", "Hold fire", "F", "F"), ("patrol", "Patrol", "P", "P"), ("back", "Fall back", "O", "O"),
        ("artillery", "Fire", "G", "G"), ("build", "Build", "B", "B") /* v0.3.3 (v033-panel, H05): one word, Fire, for G everywhere; B is Build for every builder (a squad's list opens with the trench in hand). Deed ids unchanged, so kept keys still work */, ("line", "Formation: line", "Z", "Z"), ("loose", "Formation: loose", "X", "X"), ("column", "Formation: column", "C", "C"), ("ring", "Formation: ring", "V", "V"),
        ("idle.engineers", "Next idle Engineers", "Period", "Period"), ("idle.squad", "Next idle squad", "Comma", "Comma"), ("next", "Next in selection", "Tab", "Tab"), ("map", "Map", "L", "L"), ("ship", "Headquarters", "Home", "Home"),
        ("join", "Merge squads", "J", "J"), ("part", "Split squad", "K", "K"),
        // Build 4 (the owner, 5 December 2026): T cycles direct control (first person, over the shoulder, back to commanding); I opens the research tree; F10 hides the interface.
        ("direct", "Direct control / Commander view", "T", "T"), ("research", "Research", "I", "I"), ("hide", "Hide interface", "F10", "F10"),
        // Build 5 (C0, item 11): the take-up tool is Deconstruct, on its own key. The rest of Build 5's keys are mouse and modifier gestures (CONTROLS.md 1d): Ctrl+number on men, Ctrl+click,
        // double left-click follows, double right-click forces, R / Shift+R turn a ghost, Shift+C while sprinting slides, the Sower's Space and held left.
        ("deconstruct", "Deconstruct", "U", "U"),
        // v0.1.2 (C0): every new deed, its key free in both layouts and of the build bar's letters' clashes as before (the bar's letters win while it is open). Each acts only when its
        // track lands; until then the key does nothing. Entrench takes E only with a squad selected (entrench W2); with nothing selected E turns the view (camera.right, shared by design).
        // "work" (Back to work) is gone with the cargo trucks' hauling. Point and Sweep (the spotlight) are panel buttons only.
        ("entrench", "Entrench", "E", "E"), ("stance.stand", "Stand", "LeftBracket", "LeftBracket"), ("stance.crouch", "Crouch", "RightBracket", "RightBracket"), ("stance.prone", "Lie down", "Backslash", "Backslash"),
        ("getcrate", "Get crate", "W", "Semicolon"), ("unload", "Unload", "D", "Apostrophe"), ("reverse", "Reverse", "Delete", "Delete"), ("pipette", "Same building", "Backspace", "Backspace"),
        ("floorup", "Floor up", "PageUp", "PageUp"), ("floordown", "Floor down", "PageDown", "PageDown"), ("packup", "Pack up gun", "Insert", "Insert"), ("tow", "Tow", "End", "End"),
        ("inventory", "Kit", "N", "N"), ("idle.labourers", "Next idle labourer", "Slash", "Slash"),
        // v0.1.2 (ui-build W4; B13 gap 49): the next building of ours with nothing to do (its count is on the top bar). Every letter is taken in W A S D, and Enter drops a waypoint
        // there as in the classic keys (Wave 4 join), so the keypad's point there.
        ("idle.building", "Next idle building", "Apostrophe", "KpDecimal"),
        // v0.1.2 (rtsui, B13 gap 17): the last order waiting in the queue of each group in hand is struck out.
        ("waypoint.drop", "Drop last waypoint", "Enter", "Enter"),
        // v0.3 (online war): the chat box opens on its own key. Every letter is taken in W A S D, and Enter drops a waypoint, so F2: in an online war the balance panel's F2
        // (hold to compare) is off, and this key acts only there (OnlineWarPart). F2 is one of the game's own keys, so only this deed may take it (MayTakeOwn), and back again.
        ("chat", "Chat (online war)", "F2", "F2"),
        // v0.3.2 (contract, E:/Dirtside-data/v032-prep/contract.md section 7). Calls from orbit (v032-orbit): Y is the one free letter in Classic; every letter is taken in W A S D, so Caps Lock.
        // The aim's shape while artillery is aimed (v032-guns): Z field, C walk, V hold line; they share the formation keys on purpose (SharedByDesign): they act only while aiming.
        // Until the track named lands, each key does nothing.
        ("calls", "Calls from orbit", "Y", "CapsLock"), ("aim.field", "Fire: field", "Z", "Z"), ("aim.walk", "Fire: walk", "C", "C"), ("aim.hold", "Fire: hold line", "V", "V"), // v0.3.3 (v033-panel): "Fire" as G is called; C and V also open the guns' Walk and Hold line with only guns in hand (CommandsWalk.cs)
        // v0.3.4 (v034-hand, B29): the Mend box on K, shared with Split by design (SharedByDesign): it acts only with Engineers or a Construction Vehicle in hand and no squad (Split needs
        // squads), or with the build list open (which closes for it).
        ("mend", "Mend", "K", "K"),
    ];
    /// <summary>v0.1.2 (C0; rts-ui W4 reads them, PlayCamera): the camera's own deeds, moved out of hard-coding. They act only on the view, so camera.right may share E with entrench
    /// (<see cref="SharedByDesign"/>: E entrenches with a squad selected and turns the view with nothing selected); no other two share a key, and none takes a key of <see cref="All"/> but that.</summary>
    public static readonly (string Deed, string Says, string Classic, string Wasd)[] Camera =
    [
        ("camera.left", "Turn left", "Q", "Q"), ("camera.right", "Turn right", "E", "E"), ("camera.reset", "Reset view", "GraveAccent", "GraveAccent"), ("camera.look", "Look at selected", "F3", "F3"),
        ("camera.follow", "Follow", "F4", "F4"), ("camera.spot1", "Camera spot 1", "F5", "F5"), ("camera.spot2", "Camera spot 2", "F6", "F6"), ("camera.spot3", "Camera spot 3", "F7", "F7"), ("camera.spot4", "Camera spot 4", "F8", "F8"),
    ];
    /// <summary>v0.1.2 (C0): pairs of deeds that share a key on purpose because they never act at the same moment.</summary>
    public static readonly (string A, string B)[] SharedByDesign = [("entrench", "camera.right"), /* v0.3.2 (contract; v032-guns): the aim's shapes act only while aiming */ ("aim.field", "line"), ("aim.walk", "column"), ("aim.hold", "ring"), /* v0.3.4 (v034-hand): Mend needs menders and no squad; Split needs squads */ ("mend", "part")];
    /// <summary>v0.3 (review 4): a key of <see cref="Reserved"/> that one deed may still take, because the two never act at the same moment: chat acts only in an online war, where
    /// F2's balance compare is off.</summary>
    public static bool MayTakeOwn(string deed, string key) => deed == "chat" && key == "F2";
    /// <summary>v0.1.1 (item 10, C0): direct control's own keys (<see cref="DirectPart.Own"/>), each a deed the player may change, with the same keys as before in both layouts. They act
    /// only while driving, so they may share a key with a deed of <see cref="All"/>; no two of them share one. Esc always leaves and is no deed; 1-9 no longer switch men. The keys track
    /// puts them on the Keys page, the direct track reads them (c.Map["direct.forward"]).</summary>
    public static readonly (string Deed, string Says, string Classic, string Wasd)[] Direct =
    [
        ("direct.forward", "Forward", "W", "W"), ("direct.back", "Back", "S", "S"), ("direct.left", "Left", "A", "A"), ("direct.right", "Right", "D", "D"), ("direct.sprint", "Sprint", "Shift", "Shift"),
        ("direct.crouch", "Crouch", "C", "C"), ("direct.prone", "Lie down", "Z", "Z"), ("direct.reload", "Reload", "R", "R"), ("direct.grenade", "Grenade", "G", "G"), ("direct.vault", "Vault", "Space", "Space"),
        ("direct.tube", "Launcher", "Q", "Q"),
    ];
    /// <summary>Keys the game uses outside this list, which no deed may take: the camera, menu, pause, speed, saves, panels. Camera letters only in the layout that uses them.
    /// v0.1.2 (C0): E and Q left this list: they are deeds now (entrench, camera.left, camera.right).</summary>
    public static IEnumerable<string> Reserved(bool wasd) => wasd
        ? ["Escape", "Space", "F1", "F2", "F9", "F11", "F12", "Equal", "Minus", "Shift", "Ctrl", "Alt", "Up", "Down", "Left", "Right", "W", "A", "S", "D"]
        : ["Escape", "Space", "F1", "F2", "F9", "F11", "F12", "Equal", "Minus", "Shift", "Ctrl", "Alt", "Up", "Down", "Left", "Right"];
    /// <summary>Inside direct control its own keys win over every deed (CONTROLS.md): the defaults of <see cref="Direct"/> and Esc, which always leaves. Precedence: direct control first,
    /// then hide mode, the build bar, the hands, the menu. v0.1.1 (item 10): 1-9 no longer switch men.</summary>
    public static readonly string[] DirectKeys = [.. Direct.Select(d => d.Classic), "Escape"];
    /// <summary>v0.1.1 (keys W1): keys direct control keeps for itself, which none of its deeds may take: Esc leaves; pause, saving, full screen and the developer's keys still reach the game.</summary>
    public static readonly string[] DirectFixed = ["Escape", "P", "Pause", "F9", "F11", "F12"];
    /// <summary>The words for a deed in the menu, either list.</summary>
    public static string Says(string deed) { foreach (var a in All) if (a.Deed == deed) return a.Says; foreach (var a in Direct) if (a.Deed == deed) return a.Says; foreach (var a in Camera) if (a.Deed == deed) return a.Says; return deed; }
    public static bool IsDirect(string deed) => deed.StartsWith("direct.", StringComparison.Ordinal);
    private readonly Dictionary<string, string> _now = [];
    public bool Wasd { get; private set; }
    /// <summary>The deeds the player has given another key.</summary>
    public Dictionary<string, string> Changed { get; } = [];
    public KeyMap(bool wasd = false, Dictionary<string, string>? changed = null) => Use(wasd, changed);

    public void Use(bool wasd, Dictionary<string, string>? changed = null)
    {
        Wasd = wasd; if (changed is not null && !ReferenceEquals(changed, Changed)) { Changed.Clear(); foreach (var (d, k) in changed) Changed[d] = k; }
        foreach (var a in All) _now[a.Deed] = Changed.TryGetValue(a.Deed, out var k) ? k : wasd ? a.Wasd : a.Classic;
        foreach (var a in Direct) _now[a.Deed] = Changed.TryGetValue(a.Deed, out var k) ? k : wasd ? a.Wasd : a.Classic;
        foreach (var a in Camera) _now[a.Deed] = Changed.TryGetValue(a.Deed, out var k) ? k : wasd ? a.Wasd : a.Classic;
    }
    public string this[string deed] => _now[deed];
    /// <summary>Who has a key already, or null.</summary>
    public string? TakenBy(string key) => TakenBy(key, false);
    /// <summary>The same among direct control's deeds (direct: true) or the commander's (false): the two never get in each other's way.</summary>
    public string? TakenBy(string key, bool direct) { foreach (var (d, k) in _now) if (k == key && d.StartsWith("direct.", StringComparison.Ordinal) == direct) return d; return null; }
    /// <summary>v0.1.2 (ui-build W4): the deed of the same list (direct control's, or the commander's and the camera's) that has this key besides <paramref name="deed"/>, leaving out
    /// a partner it shares the key with on purpose (<see cref="SharedByDesign"/>), or null.</summary>
    public string? HeldBesides(string key, string deed, string? skip = null) { var direct = IsDirect(deed); foreach (var (d, k) in _now) if (k == key && d != deed && d != skip && IsDirect(d) == direct && !Shared(d, deed)) return d; return null; }
    /// <summary>The two deeds share a key on purpose (E: Entrench with a squad chosen, Turn right with nothing chosen).</summary>
    public static bool Shared(string a, string b) { foreach (var (x, y) in SharedByDesign) if (x == a && y == b || x == b && y == a) return true; return false; }
    /// <summary>The partner a deed shares its key with on purpose, or null.</summary>
    public static string? SharedWith(string deed) { foreach (var (x, y) in SharedByDesign) { if (x == deed) return y; if (y == deed) return x; } return null; }
    /// <summary>How a key is written for the player: "." for Period.</summary>
    public static string Shown(string key) => key switch { "CapsLock" => "Caps Lock" /* v0.3.2 (contract) */, "Period" => ".", "Comma" => ",", "Semicolon" => ";", "Slash" => "/", "Apostrophe" => "'", "LeftBracket" => "[", "RightBracket" => "]", "Backslash" => "\\", "GraveAccent" => "`", "KpDecimal" => "Num .", _ => key };
    /// <summary>The key's name from a typed letter, or null.</summary>
    public static string? FromTyped(string typed) { if (typed.Length != 1) return null; var c = char.ToUpperInvariant(typed[0]); if (c is >= 'A' and <= 'Z' or >= '0' and <= '9') return c.ToString(); return c switch { '.' => "Period", ',' => "Comma", ';' => "Semicolon", '/' => "Slash", '\'' => "Apostrophe", '[' => "LeftBracket", ']' => "RightBracket", '`' => "GraveAccent", _ => null }; }
}
