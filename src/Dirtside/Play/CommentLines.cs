using System.Text.Json;
using Dirtside.Assets;

namespace Dirtside.Play;

// v0.3.10 (comments-lines; docs/v0310/21-comments-plan.md 4 and 6): what our soldiers say, read once from data/comments.json. Only the words, who may say them and when; the numbers are in
// planet.json look.comments (BattleData.CommentsLook). Every text is made here, once, with the directions and the bugs' names filled in, so nothing is made while playing.
// A missing or broken file means no comments; a line that can't be read is left out, with a note in the log. An empty slot (a line the owner writes) is left out without one.

/// <summary>A situation, in the order of docs/v0310/soldier-lines.md (1 to 36, then A1 to A7). Its key in data/comments.json is its name with a small first letter.</summary>
public enum Talk : byte
{
    None, MateDown, MateKilled, SergeantDown, NewSergeant, Incoming, OwnFire, Hit, Breaks, Grabbed, BurnOrGas, GroundMoves, BigBug, Swarmed, MedicArrives, Wounded, BugsSeen, Pinned, Rounds,
    Reload, Throws, Kill, MateInWay, HoldingFire, OrderPassed, Turns, FallBack, Steadies, BugPlaceGone, Clearing, GunCrew, Digging, Hauling, Quiet, FightOver, DayOrBar, Answer,
    StrikeComing, AskAircraft, AfterStrike, GunshipCrew, LifterCrew, AircraftFalls, GroundCrew,
}

/// <summary>Which limits a situation goes by: importance 1 to 3 Urgent, 4 to 6 Fight, 7 Quiet; Ask (a squad asks for aircraft) has its own; an answer goes by what it answers.</summary>
public enum TalkClass : byte { Ask, Urgent, Fight, Quiet, Answer }

/// <summary>What a man is. A line asks for all it names; none: anyone. Old: two bars or more, or a veteran; Green: no bar and green; Shaken or Steady: his nerve (look.comments).</summary>
[Flags]
public enum Talker : byte { Anyone = 0, Sergeant = 1, Medic = 2, Old = 4, Green = 8, Shaken = 16, Steady = 32 }

/// <summary>What must be true for a line. Whoever picks a line answers each of these from what our side sees; one it can't answer is not true.</summary>
public enum TalkWhen : byte
{
    None,
    // about the bugs near, in any situation. Cut: a bug beside him did it
    BugsNear, NoBugsNear, ManyBugs, FewFar, ComesHere, OutOfRange, BothSides, NoBugsSeen, Big, RoundShield, DeadNear, Cut,
    // a mate or himself down. NotFirst: not the squad's first dead
    NotFirst, Killed, SmallHit, Limps, NobodyHit, BadlyHurt, LimbGone, OnStretcher, Treating, Dragging,
    // where he is and what is there. ShutIn: in a trench or a room
    Stone, ShutIn, InTrench, Gas, Fire, StuckInGlue, GlueBeside, AtDoor, Inside, RoomClear,
    // rounds and things thrown
    NoRounds, LastMagazine, SquadLow, Empty, Grenade, IntoHole, Rocket, Charge,
    // orders and turns
    WereResting, Move, Dig, RoundSide, HalfShoots, HalfMoves,
    // a bug building or hole gone
    AnotherNear, Flamer, Burns, Hole, Engineers,
    // a gun's crew
    Loader, Layer, AboutToFire, SameTarget, ShellsByGun, ShellsLow,
    // work
    JustDone, NotDone, Carrying, MenNear, TwoCarry, JustSetDown, AlmostBuilt, Labourer,
    // the day and the bars. Dark: night and no lamp near
    Dusk, Dark, Dawn, FoughtAtNight, BurntGround, MateGotBar, GotBar,
    // answers
    MedicSetOff, Shooting, HandingOut, NoneLost, ManLost,
    // aircraft (A1 to A7). The Ask... ones: what the sergeant asks for, while he still asks
    InStrike, CraftSeen, AskBombs, AskSmoke, AskBillygoat, AskWounded, AskRounds, Asking, Sent, SentBombs, OnItsWay, BugsDied, NoneLeft, SomeLeft, OursDied, NoneDied,
    Arrived, GoesToReload, BackAgain, CraftHit, SetDown, WoundedAboard, Leaving, OnRopes, Falling, UnderIt, NearWreck, LoadHung, HangsBombs, CameHomeHit, OneOfFourLost,
    // (comments-air) the strike lands in a few seconds; bugs are in the gunship's circle; it fell out of the sky, so nobody aboard lives
    StrikeSoon, SeesBugs, NobodyOut,
}

/// <summary>A direction as the compass shows it: north is toward -Z, east toward +X.</summary>
public enum TalkWay : byte { North, East, South, West }

/// <summary>One line. Id: its place among all lines read (0 to <see cref="CommentLines.Count"/> - 1), for who keeps when it was last said. Rare: kept for look.comments.rareWords, not
/// sameWords. Slot: the owner wrote it into a slot (always Rare; not near a death, unless AfterDeath). Words: how many, for how long it shows. Answers: what a second man may answer.</summary>
public sealed class CommentLine
{
    public required int Id { get; init; }
    public required Talk Talk { get; init; }
    public required Talker Who { get; init; }
    public required TalkWhen[] When { get; init; }
    public required bool Rare { get; init; }
    public required bool Slot { get; init; }
    public required bool AfterDeath { get; init; }
    public required int Words { get; init; }
    /// <summary>The text names a direction, or a big bug: only for one our side sees.</summary>
    public required bool HasWay { get; init; }
    public required bool HasBug { get; init; }
    public CommentLine[] Answers { get; internal set; } = [];
    internal string[] Texts = [];

    /// <summary>Whether a man who is all this may say it (its <see cref="When"/> is asked apart).</summary>
    public bool Fits(Talker man) => (Who & man) == Who;

    /// <summary>The words, made when the file was read. bug: <see cref="CommentLines.BugOf"/>. "" when the line names a bug and there is none.</summary>
    public string Text(TalkWay way = TalkWay.North, int bug = -1)
    {
        if (HasBug && (uint)bug >= (uint)CommentLines.BigBugs.Length) return "";
        return Texts[(HasBug ? bug : 0) * (HasWay ? 4 : 1) + (HasWay ? (int)way & 3 : 0)];
    }
}

/// <summary>A situation and its lines (none: nobody says anything). Importance: 1 first, 7 last; 0 for Ask, and for answers, which are as important as what they answer.</summary>
public sealed record CommentTalk(Talk Talk, int Importance, TalkClass Class, CommentLine[] Lines);

/// <summary>All that our soldiers may say. Reads data/comments.json at the first <see cref="Now"/>: ask for it once while the game loads, not in the middle of a fight.</summary>
public sealed class CommentLines
{
    /// <summary>The bugs big enough to be named out loud (situation 12), by body kind.</summary>
    public static readonly string[] BigBugs = ["bug_shoveller", "bug_bier", "bug_verger", "bug_censer", "bug_taper", "bug_lych", "bug_guard", "bug_snuffer"];
    private static readonly string[] BugWords = ["Shield bug", "Tunnel bug", "Hill bug", "Glue bug", "Flame bug", "Pit bug", "Hive guard", "Rocket bug"]; // when interface.json's field book has no name
    private static readonly string[] Ways = ["north", "east", "south", "west"], WaysFirst = ["North", "East", "South", "West"];
    private const int WordsMost = 5;

    private static readonly Lazy<CommentLines> Loaded = new(Load);
    public static CommentLines Now => Loaded.Value;

    private readonly CommentTalk[] _talks;
    /// <summary>How many lines there are to say; 0: no comments.</summary>
    public int Count { get; }

    private CommentLines(CommentTalk[] talks, int count) { _talks = talks; Count = count; }

    /// <summary>A situation's lines; an empty one when the file has none.</summary>
    public CommentTalk Of(Talk t) => _talks[(int)t < _talks.Length ? (int)t : 0];

    /// <summary>A body kind's place in <see cref="BigBugs"/>, by its name in bodies.json; -1: not a big one. Ask once for each kind and keep it.</summary>
    public static int BugOf(string kind) => Array.IndexOf(BigBugs, kind);

    /// <summary>The way from here to there, so many metres along x and z.</summary>
    public static TalkWay WayOf(double x, double z) => Math.Abs(x) > Math.Abs(z) ? x > 0 ? TalkWay.East : TalkWay.West : z > 0 ? TalkWay.South : TalkWay.North;

    private static void Note(string words) => GameLog.Say(Area.Files, "Comments: " + words);

    private static CommentTalk[] Empty()
    {
        var all = new CommentTalk[Enum.GetValues<Talk>().Length]; for (var i = 0; i < all.Length; i++) all[i] = new((Talk)i, 7, TalkClass.Quiet, []); return all;
    }

    private static CommentLines Load()
    {
        try
        {
            var path = ""; for (var d = new DirectoryInfo(AssetFolder.Find()); d is not null && !File.Exists(path); d = d.Parent) path = Path.Combine(d.FullName, "data", "comments.json");
            if (File.Exists(path)) return Read(File.ReadAllText(path)); Note("no data/comments.json, so the men say nothing.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException or AssetException) { Note($"data/comments.json can't be read, so the men say nothing: {e.Message}"); }
        return new(Empty(), 0);
    }

    /// <summary>From the text of a comments.json. A text that isn't JSON throws (Load catches it); a part that makes no sense is left out and noted.</summary>
    private static CommentLines Read(string text)
    {
        var talks = Empty(); var count = 0; var asks = new Dictionary<string, List<CommentLine>>(StringComparer.Ordinal); var answers = new List<(CommentLine Line, string To)>(); var bugs = new string[BigBugs.Length];
        for (var i = 0; i < bugs.Length; i++) bugs[i] = InterfaceData.Now.App.FieldBook.GetValueOrDefault(BigBugs[i])?.Name is { Length: > 0 } n ? n : BugWords[i];
        using var file = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (file.RootElement.ValueKind != JsonValueKind.Object) { Note("data/comments.json holds no situations, so the men say nothing."); return new(talks, 0); }
        foreach (var s in file.RootElement.EnumerateObject())
        {
            if (s.Name == "_") continue;
            if (!Named(s.Name, out Talk talk) || talk == Talk.None) { Note($"no situation is called \"{s.Name}\"."); continue; }
            if (s.Value.ValueKind != JsonValueKind.Object || !s.Value.TryGetProperty("lines"u8, out var lines) || lines.ValueKind != JsonValueKind.Array) { Note($"{s.Name} has no lines."); continue; }
            var answer = talk == Talk.Answer; var importance = 0;
            if (!answer && (!s.Value.TryGetProperty("importance"u8, out var imp) || imp.ValueKind != JsonValueKind.Number || !imp.TryGetInt32(out importance) || importance > 7 || importance < (talk == Talk.AskAircraft ? 0 : 1)))
            { Note($"{s.Name} needs an importance from 1 to 7; it goes last."); importance = 7; }
            var made = new List<CommentLine>();
            foreach (var l in lines.EnumerateArray())
            {
                var say = Word(l, "say").Trim(); var slot = l.ValueKind == JsonValueKind.Object && l.TryGetProperty("slot"u8, out _);
                if (say.Contains("[LINE SLOT", StringComparison.OrdinalIgnoreCase) || slot && say == "") continue; // the owner hasn't written it: silent
                if (say == "") { Note($"{s.Name} has a line with no words."); continue; }
                var words = say.Replace("{Bug}", "a bug", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length; // every bug's name is two words
                if (words > WordsMost) { Note($"\"{say}\" ({s.Name}) is over {WordsMost} words."); continue; }
                if (!All(Word(l, "who"), out List<Talker> who) || !All(Word(l, "when"), out List<TalkWhen> when)) { Note($"\"{say}\" ({s.Name}) asks for something the game doesn't know."); continue; }
                var man = Talker.Anyone; foreach (var w in who) man |= w; var way = say.Contains("{way}", StringComparison.Ordinal) || say.Contains("{Way}", StringComparison.Ordinal); var bug = say.Contains("{Bug}", StringComparison.Ordinal);
                var texts = new string[(bug ? bugs.Length : 1) * (way ? 4 : 1)];
                for (var i = 0; i < texts.Length; i++)
                {
                    var t = say; if (bug) t = t.Replace("{Bug}", bugs[way ? i / 4 : i], StringComparison.Ordinal);
                    if (way) t = t.Replace("{way}", Ways[i % 4], StringComparison.Ordinal).Replace("{Way}", WaysFirst[i % 4], StringComparison.Ordinal); texts[i] = t;
                }
                if (texts[0].Contains('{')) { Note($"\"{say}\" ({s.Name}) has a name in curly brackets the game doesn't know."); continue; }
                var to = Word(l, "to"); if (answer && to == "") { Note($"\"{say}\" ({s.Name}) answers nothing."); continue; }
                var line = new CommentLine { Id = count++, Talk = talk, Who = man, When = [.. when], Rare = slot || Yes(l, "rare"), Slot = slot, AfterDeath = Yes(l, "evenAfterDeath"), Words = words, HasWay = way, HasBug = bug, Texts = texts };
                made.Add(line); if (answer) answers.Add((line, to)); if (Word(l, "asks") is { Length: > 0 } ask) { if (!asks.TryGetValue(ask, out var same)) asks[ask] = same = []; same.Add(line); }
            }
            talks[(int)talk] = new(talk, importance, answer ? TalkClass.Answer : importance switch { 0 => TalkClass.Ask, <= 3 => TalkClass.Urgent, <= 6 => TalkClass.Fight, _ => TalkClass.Quiet }, [.. made]);
        }
        // An answer names one line (its "asks") or a whole situation.
        foreach (var (line, to) in answers)
        {
            if (asks.TryGetValue(to, out var asked)) foreach (var l in asked) l.Answers = [.. l.Answers, line];
            else if (Named(to, out Talk talk) && talk is not (Talk.None or Talk.Answer)) foreach (var l in talks[(int)talk].Lines) l.Answers = [.. l.Answers, line];
            else Note($"\"{line.Texts[0]}\" answers \"{to}\", which nobody says.");
        }
        if (count == 0) Note("data/comments.json has no line to say."); return new(talks, count);
    }

    private static string Word(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static bool Yes(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
    /// <summary>A name with a small first letter, as the file writes it. Never a number: Enum.TryParse would take one.</summary>
    private static bool Named<T>(string name, out T value) where T : struct, Enum { value = default; return name.Length > 0 && char.IsAsciiLetterLower(name[0]) && !name.Contains(',') && Enum.TryParse(name, true, out value) && Enum.IsDefined(value); }
    private static bool All<T>(string names, out List<T> found) where T : struct, Enum
    {
        found = []; foreach (var n in names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) { if (!Named(n, out T t)) return false; found.Add(t); }
        return true;
    }
}
