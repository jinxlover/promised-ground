using System.Reflection;
using System.Text.Json;
using Dirtside.Assets;

namespace Dirtside.Audio;

/// <summary>A category's level (dB), its zoom curve (extra dB zoomed all the way out), whether its sounds have a place, and (v0.3.10) what its sounds use when
/// their own row says nothing: where near turns to far (metres), the limiter they go through and the most their pitch may vary (semitones).</summary>
public readonly record struct CategoryLevel(float Db, float WideZoomDb, bool Positional, float NearEnd = 35, float FarFull = 140, LimitGroup Limit = LimitGroup.Rest, float MostPitch = 12);

/// <summary>v0.3.10: how the ears place a sound (data/audio.json "ears"): where near turns to far for a sound that says nothing of its own (metres), how far to one side
/// a sound square to one side goes (0..1), the metres within which that goes evenly through the middle, the far takes' level (dB), and the lowest and
/// highest pitch something moving may reach as it goes and comes (1 = as recorded).</summary>
public sealed record EarsData(float NearEnd, float FarFull, float PanWide, float PanNear, float FarDb, float PitchLeast, float PitchMost);

/// <summary>v0.3.10: recorded passes (data/audio.json "passes"): seconds one fades over when its craft turns away, is hit, or it joins late; the degrees off the way it flew
/// when its recording began from which it counts as turned away; the seconds its nearest moment may come early or late before the recording ends; the game speed from which none are
/// played; and seconds before and after the nearest moment the battle steps back.</summary>
public sealed record PassData(float Fade, float Turned, float Slips, float MostRate, float DuckAround);

/// <summary>The ducking bus: a big blast near the ears pushes the target categories down for a moment (data/audio.json "duck").</summary>
public sealed record DuckData(float TriggerKg, float Within, float Db, float Attack, float Hold, float Release, string[] Targets);

/// <summary>v0.3.10: a call on the radio (a sound with "stepBack"): everything but the bursts goes down by Db over Attack seconds, stays so for Hold, comes back over Release (data/audio.json "radio").</summary>
public sealed record RadioData(float Db, float Attack, float Hold, float Release);

/// <summary>v0.3.10: the four limiters (data/audio.json "limiters"): one for each <see cref="LimitGroup"/>, and the last over their sum, the interface and the music.</summary>
public sealed record LimitersData(LimiterData Bursts, LimiterData Guns, LimiterData Rest, LimiterData Last)
{
    public LimiterData Of(LimitGroup g) => g switch { LimitGroup.Bursts => Bursts, LimitGroup.Guns => Guns, _ => Rest };
}

/// <summary>The numbers the bug sounds use (data/audio.json "swarm"); the sounds track reads them.</summary>
public sealed record SwarmData(int Grid, float ChitterPerSecond, float ChitterWithin, float ChitterMaxZoom, int DeathsPerTick, int MassDeathCount);

/// <summary>How the live game turns what happens into sound (data/audio.json "hooks", the sounds track): how many of each kind a tick passes on,
/// how far engines, machines, diggers and links are heard from, and the rhythm of digging. Missing numbers take these first values.</summary>
public sealed record HookData
{
    public int Shots { get; init; } = 9;
    public int Blasts { get; init; } = 6;
    public int Hits { get; init; } = 3;
    public int Engines { get; init; } = 8;
    public float EngineWithin { get; init; } = 250;
    /// <summary>Metres a second at which an engine sounds flat out (its pitchBySpeed reached).</summary>
    public float EngineTopSpeed { get; init; } = 12;
    public int Machines { get; init; } = 6;
    public float MachineWithin { get; init; } = 150;
    public int Fires { get; init; } = 6;
    public float FireWithin { get; init; } = 200;
    public int Diggers { get; init; } = 4;
    public float DigWithin { get; init; } = 60;
    public float DigEvery { get; init; } = 1.1f;
    public int Links { get; init; } = 3;
    public float LinkWithin { get; init; } = 300;
    public float SwarmCellLeast { get; init; } = 25;
    public float SwarmCellMost { get; init; } = 200;
    public float SwarmDbPerDoubling { get; init; } = 3;
    public float SwarmDbAtOne { get; init; } = -9;
    public float ChitterQuietAfterDeath { get; init; } = 1.5f;
    public float MassWithin { get; init; } = 20;
    public float RocketSpeed { get; init; } = 150;
    public float RocketMostSeconds { get; init; } = 4.5f;
    public float DistantFrom { get; init; } = 300;
    public float DistantFull { get; init; } = 30;
    public float OrderEvery { get; init; } = 0.12f;
    /// <summary>The swarm bed's loudest (dB over its level), however many bugs.</summary>
    public float SwarmDbMost { get; init; } = 24;
    /// <summary>An engine's level standing still (dB); flat out it is 0.</summary>
    public float EngineIdleDb { get; init; } = -5;
    /// <summary>Seconds far fighting takes to die away from the distant bed.</summary>
    public float DistantFade { get; init; } = 4;
    // Build 5 (sound-final): the Sower, the Plough, the tunnel heave and the bugs' growing buildings.
    /// <summary>Metres beyond which a Sower's ripple is heard as one far take (sowerFar) instead of each launch and its howl.</summary>
    public float SowerFarFrom { get; init; } = 300;
    /// <summary>The least seconds between two far takes of one Sower (a ripple is 16 rockets in 4 s).</summary>
    public float SowerFarEvery { get; init; } = 5;
    /// <summary>The Sower rocket's howl: how fast it travels (m/s) and the most seconds it is heard.</summary>
    public float SowerSpeed { get; init; } = 250;
    public float SowerMostSeconds { get; init; } = 6;
    /// <summary>Ploughs heard at once, how far, how long the work loop lasts after a scoop begins (s), how long the lift takes (s), and the work loop's level outside the lift (dB).</summary>
    public int Ploughs { get; init; } = 3;
    public float PloughWithin { get; init; } = 200;
    public float PloughHold { get; init; } = 4;
    public float PloughLift { get; init; } = 1.2f;
    public float PloughLowDb { get; init; } = -6;
    /// <summary>Moving heaves heard at once, how far, and how long one rumbles after its last sign (s; the rules give one each second).</summary>
    public int Heaves { get; init; } = 3;
    public float HeaveWithin { get; init; } = 400;
    public float HeaveHold { get; init; } = 1.6f;
    /// <summary>How far a bug building growing is heard, and the seconds between its wet swells.</summary>
    public float GrowWithin { get; init; } = 250;
    public float GrowEvery { get; init; } = 3.5f;
    // v0.3.1 (plan 04): the charge's brace, and who tore a part.
    /// <summary>Metres around a bracing big bug in which the chitter stops for the brace (the silence is the warning).</summary>
    public float BraceHush { get; init; } = 20;
    /// <summary>Metres from a man losing a part within which a striking Blade bug or Biter counts as the one that did it.</summary>
    public float StrikeNear { get; init; } = 3.5f;
}

/// <summary>One song of the soundtrack: a name, its file under assets, and its own level trim (dB).</summary>
public sealed record Song(string Name, string File, float TrimDb);

/// <summary>The soundtrack's playlist and levels (data/audio.json "music").</summary>
public sealed record MusicData(Song[] Calm, Song[] Battle, float Fade, float CalmAfter, float MusicDb, float MenuDb, float DuckDb, float SilenceBetween)
{
    /// <summary>Outside a war: a shot or a blast this many seconds ago still counts as fighting.</summary>
    public float FightingWithin { get; init; } = 5;
}

/// <summary>The film viewer's sounds (data/audio.json "scene"), as <see cref="SoundTable"/> hands them out.</summary>
public sealed record SceneSounds(
    IReadOnlyDictionary<string, WeaponSound> Weapons, IReadOnlyDictionary<string, SoundDef> Launchers, IReadOnlyDictionary<string, SoundDef> Munitions,
    IReadOnlyDictionary<string, VehicleSound> Vehicles, SoundDef Airburst155, SoundDef Delay155, SoundDef RpgOnHull, SoundDef SnowBurst, SoundDef DebrisEarth,
    SoundDef DebrisMetal, SoundDef Strike, SoundDef ClipPing, SoundDef RocketFlight, SoundDef Fire, SoundDef CookoffPop, SoundDef CookoffCrackle,
    SoundDef CookoffSecondary, SoundDef SmokeHiss, SoundDef Wind, SoundDef Step, SoundDef Crawl);

/// <summary>
/// Every sound number of the game, read from data/audio.json (the copy beside the assets when there is one, otherwise the copy built into
/// the program). A file that can't be read, or a row with a wrong or missing value, is an <see cref="AssetException"/> that names the
/// file and the row in plain words.
/// </summary>
public sealed class AudioData
{
    public float MasterDb { get; private init; }
    /// <summary>The effects' level while the game menu is open over a battle (0..1).</summary>
    public float MenuDuck { get; private init; }
    public float SpeedOfSound { get; private init; }
    public int OneShots { get; private init; }
    public int Loops { get; private init; }
    /// <summary>v0.1.3 (perf, playtests 36, 46): one sound again within <see cref="MergeWithin"/> seconds of its start, within <see cref="MergeMetres"/> (or that share of the
    /// listener's distance, whichever is more), joins the one playing: louder by the copies' power sum, at most <see cref="MergeMostDb"/>, instead of taking a voice.</summary>
    public float MergeWithin { get; private init; } public float MergeMetres { get; private init; } public float MergeShare { get; private init; } public float MergeMostDb { get; private init; }
    /// <summary>v0.1.3: when the voices are full, a sound with many copies playing gives way before a rare one: its claim is divided by 1 + this x (copies - 1).</summary>
    public float Rarity { get; private init; }
    /// <summary>A group's next take is never one of its last this many (fewer when the group has fewer takes).</summary>
    public int NoRepeat { get; private init; }
    public required EarsData Ears { get; init; }
    public required PassData Passes { get; init; }
    public IReadOnlyDictionary<SoundCategory, CategoryLevel> Categories { get; private init; } = new Dictionary<SoundCategory, CategoryLevel>();
    public required DuckData Duck { get; init; }
    public required RadioData Radio { get; init; }
    public required LimitersData Limiters { get; init; }
    public required SwarmData Swarm { get; init; }
    /// <summary>The live game's sounds by name (rifle, blast_155, wind ...).</summary>
    public IReadOnlyDictionary<string, SoundDef> Sounds { get; private init; } = new Dictionary<string, SoundDef>();
    /// <summary>Sounds whose new takes wait for the owner's yes on the listening board (data/audio.json "waiting"): their groups may be
    /// missing from the bank, and then they play nothing. Every other sound must have its takes.</summary>
    public IReadOnlySet<string> Waiting { get; private init; } = new HashSet<string>();
    public required SceneSounds Scene { get; init; }
    public required MusicData Music { get; init; }
    /// <summary>How happenings become sounds in the live game (optional block "hooks").</summary>
    public HookData Hooks { get; init; } = new();
    /// <summary>v0.3.10 (issue 92): our aircraft, the strip and the Rocket bug (optional block "air").</summary>
    public AirData Air { get; init; } = new();
    /// <summary>Where it was read from (a path, or "built in").</summary>
    public string From { get; private init; } = "";

    private static AudioData? _current;
    private static readonly object Gate = new();

    /// <summary>The game's sound numbers, read once.</summary>
    public static AudioData Current
    {
        get
        {
            if (_current is { } c) return c;
            lock (Gate) return _current ??= LoadUsual();
        }
    }

    /// <summary>The live game's sound of this name; an <see cref="AssetException"/> when audio.json has no such row.</summary>
    public SoundDef Sound(string name) => Sounds.TryGetValue(name, out var d) ? d : throw new AssetException(From, $"there is no sound \"{name}\" in data/audio.json");

    /// <summary>data/audio.json beside the assets (walking up from them), else the copy built into the program.</summary>
    public static AudioData LoadUsual()
    {
        string? path = null;
        try { for (var d = new DirectoryInfo(AssetFolder.Find()); d is not null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "data", "audio.json"))) { path = Path.Combine(d.FullName, "data", "audio.json"); break; } }
        catch (DirectoryNotFoundException) { }
        if (path is not null) return Load(path);
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("audio.json") ?? throw new AssetException("data/audio.json", "the sound numbers are missing (neither beside the assets nor built in)");
        using var r = new StreamReader(s);
        return Read(r.ReadToEnd(), "data/audio.json (built in)");
    }

    public static AudioData Load(string path)
    {
        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new AssetException(path, $"the sound numbers could not be read: {e.Message}"); }
        return Read(text, path);
    }

    /// <summary>From the text of an audio.json; <paramref name="from"/> names it in messages.</summary>
    public static AudioData Read(string text, string from)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); }
        catch (JsonException e) { throw new AssetException(from, $"the sound numbers are not valid JSON: {e.Message}"); }
        using (doc)
        {
            var p = new Reader(from);
            var root = p.Object(doc.RootElement, "the file");
            var ej = p.Child(root, "ears", "the file");
            var ears = new EarsData(p.Number(ej, "nearEnd", "ears", 35, 0), p.Number(ej, "farFull", "ears", 140, 1), p.Number(ej, "panWide", "ears", 0.85f, 0, 1), p.Number(ej, "panNear", "ears", 2, 0.01f), p.Number(ej, "farDb", "ears", 0, -40, 6),
                p.Number(ej, "pitchLeast", "ears", 0.7f, 0.1f, 1), p.Number(ej, "pitchMost", "ears", 1.5f, 1, 4));
            var cats = new Dictionary<SoundCategory, CategoryLevel>(); p.Categories = cats;
            var catsJson = p.Child(root, "categories", "the file");
            var music = p.Child(root, "music", "the file");
            var musicDb = p.Number(music, "musicDb", "music", -14, -80, 12);
            foreach (var c in Enum.GetValues<SoundCategory>())
            {
                var name = c.ToString().ToLowerInvariant();
                // The music's level is one number, music.musicDb (a "music" row here would be a second one that does nothing).
                if (c == SoundCategory.Music && !catsJson.TryGetProperty(name, out _)) { cats[c] = new CategoryLevel(musicDb, 0, false); continue; }
                var row = p.Child(catsJson, name, "categories");
                cats[c] = new CategoryLevel(p.Number(row, "db", $"category {name}"), p.Number(row, "wideZoomDb", $"category {name}", 0), p.Bool(row, "positional", true),
                    p.Number(row, "nearEnd", $"category {name}", ears.NearEnd, 0), p.Number(row, "farFull", $"category {name}", ears.FarFull, 1),
                    p.Limit(row, $"category {name}", LimitGroup.Rest), p.Number(row, "mostPitch", $"category {name}", 12, 0, 12));
            }
            var voices = p.Child(root, "voices", "the file");
            var duck = p.Child(root, "duck", "the file");
            var radio = p.Child(root, "radio", "the file");
            var limiters = p.Child(root, "limiters", "the file");
            var passes = p.Child(root, "passes", "the file");
            LimiterData Limiter(string n) { var e = p.Child(limiters, n, "limiters"); var where = $"limiters {n}"; return new LimiterData(p.Number(e, "ceiling", where, null, -40, 0), p.Number(e, "knee", where, 0, 0, 24), p.Number(e, "release", where, 0.25f, 0.005f, 5)); }
            var swarm = p.Child(root, "swarm", "the file");
            var sounds = new Dictionary<string, SoundDef>();
            foreach (var s in p.Child(root, "sounds", "the file").EnumerateObject())
                if (s.Name != "_") sounds[s.Name] = p.Def(s.Value, $"sound {s.Name}", s.Name);
            var waiting = new HashSet<string>();
            if (root.TryGetProperty("waiting"u8, out var wl))
            {
                if (wl.ValueKind != JsonValueKind.Array) throw p.Wrong("waiting", "should be a list of sound names");
                foreach (var w in wl.EnumerateArray())
                    if (w.ValueKind != JsonValueKind.String || w.GetString() is not { } name || !sounds.ContainsKey(name)) throw p.Wrong("waiting", $"\"{w}\" is not a sound in \"sounds\"");
                    else waiting.Add(name);
            }
            var scene = p.Child(root, "scene", "the file");
            SoundDef One(string name) => p.Def(p.Child(scene, name, "scene"), $"scene {name}", name);
            Dictionary<string, SoundDef> Table(string name)
            {
                var t = new Dictionary<string, SoundDef>();
                foreach (var row in p.Child(scene, name, "scene").EnumerateObject()) if (row.Name != "_") t[row.Name] = p.Def(row.Value, $"scene {name} {row.Name}", row.Name);
                return t;
            }
            var weapons = new Dictionary<string, WeaponSound>();
            foreach (var row in p.Child(scene, "weapons", "scene").EnumerateObject())
                if (row.Name != "_") weapons[row.Name] = new WeaponSound(p.Def(row.Value, $"scene weapons {row.Name}", row.Name), (int)p.Number(row.Value, "clipPingEvery", $"scene weapons {row.Name}", 0));
            var vehicles = new Dictionary<string, VehicleSound>();
            foreach (var row in p.Child(scene, "vehicles", "scene").EnumerateObject())
                if (row.Name != "_")
                {
                    var where = $"scene vehicles {row.Name}";
                    vehicles[row.Name] = new VehicleSound(p.Def(p.Child(row.Value, "engine", where), where + " engine", row.Name + " engine"),
                        p.Def(p.Child(row.Value, "gear", where), where + " gear", row.Name + " gear"), p.Number(row.Value, "topSpeed", where));
                }
            Song[] Songs(string list)
            {
                if (!music.TryGetProperty(list, out var a) || a.ValueKind != JsonValueKind.Array) throw p.Wrong($"music {list}", "is missing or is not a list of songs");
                var songs = new List<Song>();
                foreach (var e in a.EnumerateArray())
                {
                    var where = $"music {list} song {songs.Count + 1}";
                    var file = p.Text(e, "file", where);
                    songs.Add(new Song(p.Text(e, "name", where, file), file, p.Number(e, "trimDb", where, 0)));
                }
                return songs.ToArray();
            }
            var hooks = new HookData();
            if (root.TryGetProperty("hooks"u8, out var hk))
            {
                p.Object(hk, "\"hooks\"");
                float H(string n, float usual, float min = 0, float max = 100000) => p.Number(hk, n, "hooks", usual, min, max);
                hooks = new HookData
                {
                    Shots = (int)H("shots", 9, 1, 64), Blasts = (int)H("blasts", 6, 1, 64), Hits = (int)H("hits", 3, 1, 64), Engines = (int)H("engines", 8, 0, 32), EngineWithin = H("engineWithin", 250), EngineTopSpeed = H("engineTopSpeed", 12, 0.1f),
                    Machines = (int)H("machines", 6, 0, 32), MachineWithin = H("machineWithin", 150), Fires = (int)H("fires", 6, 0, 32), FireWithin = H("fireWithin", 200),
                    Diggers = (int)H("diggers", 4, 0, 32), DigWithin = H("digWithin", 60), DigEvery = H("digEvery", 1.1f, 0.1f), Links = (int)H("links", 3, 0, 16), LinkWithin = H("linkWithin", 300),
                    SwarmCellLeast = H("swarmCellLeast", 25, 1), SwarmCellMost = H("swarmCellMost", 200, 1), SwarmDbPerDoubling = H("swarmDbPerDoubling", 3, 0, 24), SwarmDbAtOne = H("swarmDbAtOne", -9, -80, 24),
                    ChitterQuietAfterDeath = H("chitterQuietAfterDeath", 1.5f), MassWithin = H("massWithin", 20), RocketSpeed = H("rocketSpeed", 150, 1), RocketMostSeconds = H("rocketMostSeconds", 4.5f, 0.1f),
                    DistantFrom = H("distantFrom", 300), DistantFull = H("distantFull", 30, 1), OrderEvery = H("orderEvery", 0.12f),
                    SwarmDbMost = H("swarmDbMost", 24, -80, 40), EngineIdleDb = H("engineIdleDb", -5, -60, 0), DistantFade = H("distantFade", 4, 0.1f),
                    SowerFarFrom = H("sowerFarFrom", 300), SowerFarEvery = H("sowerFarEvery", 5, 0.1f), SowerSpeed = H("sowerSpeed", 250, 1), SowerMostSeconds = H("sowerMostSeconds", 6, 0.1f),
                    Ploughs = (int)H("ploughs", 3, 0, 16), PloughWithin = H("ploughWithin", 200), PloughHold = H("ploughHold", 4, 0.1f), PloughLift = H("ploughLift", 1.2f, 0.05f), PloughLowDb = H("ploughLowDb", -6, -60, 0),
                    Heaves = (int)H("heaves", 3, 0, 16), HeaveWithin = H("heaveWithin", 400), HeaveHold = H("heaveHold", 1.6f, 0.1f), GrowWithin = H("growWithin", 250), GrowEvery = H("growEvery", 3.5f, 0.1f),
                    BraceHush = H("braceHush", 20), StrikeNear = H("strikeNear", 3.5f),
                };
            }
            var air = new AirData();
            if (root.TryGetProperty("air"u8, out var aj))
            {
                p.Object(aj, "\"air\"");
                float A(string n, float usual, float min = 0, float max = 100000) => p.Number(aj, n, "air", usual, min, max);
                air = new AirData
                {
                    Crafts = (int)A("crafts", 3, 1, 16), Within = A("within", 2500, 1), WideView = A("wideView", 600), WorkWithin = A("workWithin", 60), LoopsBelow = A("loopsBelow", 8, 1),
                    StartRise = A("startRise", 8, 0.1f), StartDb = A("startDb", -14, -60, 12), StandsOff = A("standsOff", 4), GroundDb = A("groundDb", -5, -60, 12), GroundPitch = A("groundPitch", 0.93f, 0.5f, 2),
                    RunDb = A("runDb", -8, -60, 12), WashHigh = A("washHigh", 30, 1), WashWithin = A("washWithin", 60), WashDb = A("washDb", -12, -60, 12), WheelsFull = A("wheelsFull", 25, 1),
                    WheelsDb = A("wheelsDb", -12, -60, 12), ClimbAgain = A("climbAgain", 8, 0.5f), PassLead = A("passLead", 5.5f, 1, 20), PassWithin = A("passWithin", 600), PassFansWithin = A("passFansWithin", 250),
                    PassLeast = A("passLeast", 20, 5), PassTurn = A("passTurn", 0.08f, 0.001f), PassLow = A("passLow", 35), PassCross = A("passCross", 150), PassAgain = A("passAgain", 5), PassJump = A("passJump", 150, 20),
                    PassLoopDb = A("passLoopDb", -8, -60, 12), HurtBelow = A("hurtBelow", 0.5f, 0, 1), BurnsBelow = A("burnsBelow", 0.3f, 0, 1), BurnDb = A("burnDb", -5, -60, 12), HitLeast = A("hitLeast", 0.015f, 0, 1),
                    HitAgain = A("hitAgain", 0.6f, 0.05f), SettleLeast = A("settleLeast", 8, 1), SettleMost = A("settleMost", 20, 1), SettleFor = A("settleFor", 90), CannonEvery = A("cannonEvery", 1.25f, 0.2f),
                    ChinEvery = A("chinEvery", 1.45f, 0.2f), StrikesEvery = A("strikesEvery", 0.3f, 0.05f), TurnWithin = A("turnWithin", 35), TurnLeast = A("turnLeast", 0.3f), Rockets = (int)A("rockets", 4, 0, 16),
                    DropEvery = A("dropEvery", 0.3f, 0.05f), FallBefore = A("fallBefore", 2.2f), FallEvery = A("fallEvery", 0.7f, 0.05f), CrackleEvery = A("crackleEvery", 1.6f, 0.1f),
                    CrackleWithin = A("crackleWithin", 70), Held = A("held", 2.5f), HeldWithin = A("heldWithin", 250), RainAfter = A("rainAfter", 1.2f), FireJoin = A("fireJoin", 45), RopeAfter = A("ropeAfter", 0.5f),
                    WinchEvery = A("winchEvery", 7.5f, 1), TrolleyDb = A("trolleyDb", -6, -60, 12), LayEvery = A("layEvery", 8, 0.5f), LayGap = A("layGap", 1.5f, 0.1f), Hangars = (int)A("hangars", 2, 0, 8),
                    Darts = (int)A("darts", 4, 0, 12), DartWithin = A("dartWithin", 1200), DartClimb = A("dartClimb", 0.45f, 0, 1), DartClimbFrom = A("dartClimbFrom", 500, 1), DartPass = A("dartPass", 60),
                    DartGroundDb = A("dartGroundDb", -6, -60, 12), Breaths = (int)A("breaths", 2, 0, 8), BreathWithin = A("breathWithin", 70), BreathWalkDb = A("breathWalkDb", -4, -60, 12),
                };
            }
            var data = new AudioData
            {
                Hooks = hooks,
                Air = air,
                From = from,
                MasterDb = p.Number(root, "master", "the file"),
                MenuDuck = p.Number(root, "menuDuck", "the file", 0.45f, 0, 1),
                SpeedOfSound = p.Number(root, "speedOfSound", "the file", 343, 1),
                OneShots = (int)p.Number(voices, "oneShots", "voices", 64, 1, 512),
                Loops = (int)p.Number(voices, "loops", "voices", 32, 1, 512),
                MergeWithin = p.Number(voices, "mergeWithin", "voices", 0.12f, 0, 2), MergeMetres = p.Number(voices, "mergeMetres", "voices", 4, 0, 1000),
                MergeShare = p.Number(voices, "mergeShare", "voices", 0.08f, 0, 1), MergeMostDb = p.Number(voices, "mergeMostDb", "voices", 6, 0, 24), Rarity = p.Number(voices, "rarity", "voices", 0.5f, 0, 10),
                NoRepeat = (int)p.Number(root, "noRepeat", "the file", 2, 0, 16),
                Ears = ears,
                Passes = new PassData(p.Number(passes, "fade", "passes", 0.3f, 0.01f), p.Number(passes, "turned", "passes", 35, 1), p.Number(passes, "slips", "passes", 1.5f, 0.1f), p.Number(passes, "mostRate", "passes", 4, 0.1f), p.Number(passes, "duckAround", "passes", 1, 0)),
                Categories = cats,
                Duck = new DuckData(p.Number(duck, "triggerKg", "duck"), p.Number(duck, "within", "duck", min: 0), p.Number(duck, "db", "duck", max: 0),
                    p.Number(duck, "attack", "duck", min: 0.001f), p.Number(duck, "hold", "duck", min: 0), p.Number(duck, "release", "duck", min: 0.01f), p.Targets(duck)),
                Radio = new RadioData(p.Number(radio, "db", "radio", max: 0), p.Number(radio, "attack", "radio", min: 0.001f), p.Number(radio, "hold", "radio", min: 0), p.Number(radio, "release", "radio", min: 0.01f)),
                Limiters = new LimitersData(Limiter("bursts"), Limiter("guns"), Limiter("rest"), Limiter("last")),
                Swarm = new SwarmData((int)p.Number(swarm, "grid", "swarm"), p.Number(swarm, "chitterPerSecond", "swarm"), p.Number(swarm, "chitterWithin", "swarm"),
                    p.Number(swarm, "chitterMaxZoom", "swarm"), (int)p.Number(swarm, "deathsPerTick", "swarm"), (int)p.Number(swarm, "massDeathCount", "swarm")),
                Sounds = sounds,
                Waiting = waiting,
                Scene = new SceneSounds(weapons, Table("launchers"), Table("munitions"), vehicles, One("airburst155"), One("delay155"), One("rpgOnHull"), One("snowBurst"),
                    One("debrisEarth"), One("debrisMetal"), One("strike"), One("clipPing"), One("rocketFlight"), One("fire"), One("cookoffPop"), One("cookoffCrackle"),
                    One("cookoffSecondary"), One("smokeHiss"), One("wind"), One("step"), One("crawl")),
                Music = new MusicData(Songs("calm"), Songs("battle"), p.Number(music, "fade", "music", 6, 0, 60), p.Number(music, "calmAfter", "music", 30, 0),
                    musicDb, p.Number(music, "menuDb", "music", -18, -80, 12), p.Number(music, "duckDb", "music", -3, -40, 0),
                    p.Number(music, "silenceBetween", "music", 0, 0, 600)) { FightingWithin = p.Number(music, "fightingWithin", "music", 5, 0, 600) },
            };
            return data;
        }
    }

    /// <summary>Reads values with messages that say where the mistake is.</summary>
    private sealed class Reader(string from)
    {
        /// <summary>The categories, read before any sound: a sound's row takes from its category what it doesn't say.</summary>
        public Dictionary<SoundCategory, CategoryLevel> Categories = [];

        public AssetException Wrong(string where, string what) => new(from, $"{where}: {what}");

        public JsonElement Object(JsonElement e, string where) => e.ValueKind == JsonValueKind.Object ? e : throw Wrong(where, "should be an object { ... }");

        public JsonElement Child(JsonElement e, string name, string where) =>
            e.TryGetProperty(name, out var c) ? Object(c, $"{where} \"{name}\"") : throw Wrong(where, $"\"{name}\" is missing");

        public float Number(JsonElement e, string name, string where, float? fallback = null, float min = float.MinValue, float max = float.MaxValue)
        {
            if (!e.TryGetProperty(name, out var v))
                return fallback ?? throw Wrong(where, $"\"{name}\" is missing");
            if (v.ValueKind != JsonValueKind.Number || !v.TryGetSingle(out var x) || !float.IsFinite(x))
                throw Wrong(where, $"\"{name}\" should be a number, not {v.GetRawText()}");
            if (x < min || x > max)
                throw Wrong(where, $"\"{name}\" is {x}, but it must be between {min} and {max}");
            return x;
        }

        public bool Bool(JsonElement e, string name, bool fallback) =>
            !e.TryGetProperty(name, out var v) ? fallback : v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : throw Wrong("", $"\"{name}\" should be true or false");

        public string Text(JsonElement e, string name, string where, string? fallback = null)
        {
            if (!e.TryGetProperty(name, out var v))
                return fallback ?? throw Wrong(where, $"\"{name}\" is missing");
            return v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : throw Wrong(where, $"\"{name}\" should be a name in quotes");
        }

        public string? Maybe(JsonElement e, string name, string where) => e.TryGetProperty(name, out _) ? Text(e, name, where) : null;

        public LimitGroup Limit(JsonElement e, string where, LimitGroup usual)
        {
            if (Maybe(e, "limit", where) is not { } name) return usual;
            return Enum.TryParse<LimitGroup>(name, true, out var g) && Enum.IsDefined(g) ? g : throw Wrong(where, $"\"limit\" is \"{name}\"; it should be one of {string.Join(", ", Enum.GetNames<LimitGroup>()).ToLowerInvariant()}");
        }

        public string[] Targets(JsonElement duck)
        {
            if (!duck.TryGetProperty("targets"u8, out var a) || a.ValueKind != JsonValueKind.Array) throw Wrong("duck", "\"targets\" should be a list of categories");
            var list = new List<string>();
            foreach (var t in a.EnumerateArray())
            {
                var name = t.GetString() ?? "";
                if (name != "weapons_small" && !Enum.TryParse<SoundCategory>(name, true, out _)) throw Wrong("duck", $"target \"{name}\" is not a category (or weapons_small)");
                list.Add(name);
            }
            return list.ToArray();
        }

        public SoundDef Def(JsonElement e, string where, string name)
        {
            Object(e, where);
            string near; string[]? layers = null;
            if (e.TryGetProperty("layers"u8, out var l))
            {
                if (l.ValueKind != JsonValueKind.Array || l.GetArrayLength() == 0) throw Wrong(where, "\"layers\" should be a list of sound groups");
                var all = l.EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
                if (all.Any(x => x.Length == 0)) throw Wrong(where, "\"layers\" has an empty name");
                near = all[0]; layers = all.Length > 1 ? all[1..] : null;
            }
            else near = Text(e, "takes", where);
            var catName = Text(e, "cat", where);
            if (!Enum.TryParse<SoundCategory>(catName, true, out var cat) || !Enum.IsDefined(cat)) throw Wrong(where, $"\"cat\" is \"{catName}\", which is not a category ({string.Join(", ", Enum.GetNames<SoundCategory>()).ToLowerInvariant()})");
            var usual = Categories[cat];
            float nearEnd = Number(e, "nearEnd", where, usual.NearEnd, 0), farFull = Number(e, "farFull", where, usual.FarFull, 1);
            if (farFull <= nearEnd) throw Wrong(where, $"\"farFull\" ({farFull}) should be more than \"nearEnd\" ({nearEnd})");
            return new SoundDef(near, Maybe(e, "far", where), cat, Number(e, "db", where, null, -80, 24), Number(e, "ref", where, 10, 0.1f),
                MathF.Min(Number(e, "pitch", where, 0.68f, 0, 12), usual.MostPitch), Number(e, "vol", where, 1.5f, 0, 24), (int)Number(e, "max", where, 8, 1, 256), Bool(e, "loop", false))
            {
                NearEnd = nearEnd, FarFull = farFull, Limit = Limit(e, where, usual.Limit), Pass = Bool(e, "pass", false), StepBack = Bool(e, "stepBack", false),
                Name = name, Layers = layers, Class = (int)Number(e, "class", where, 2, 0, 4), Fallback = Maybe(e, "fallback", where), FarFallback = Maybe(e, "farFallback", where),
                Before = Number(e, "before", where, 0, 0), After = Number(e, "after", where, 0, 0), PitchBySpeed = Number(e, "pitchBySpeed", where, 0), FadeOut = Number(e, "fadeOut", where, 0.5f, 0.01f),
                Cooldown = Number(e, "cooldown", where, 0, 0, 600), TakeCooldown = Number(e, "takeCooldown", where, 0, 0, 600), MustPlay = Bool(e, "mustPlay", false), // v0.3.1 (plan 04)
            };
        }
    }
}
