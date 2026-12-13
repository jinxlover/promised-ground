using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

/// <summary>
/// v0.1.5 (spectate): the one battle the main menu's "Spectate battle" plays, nobody playing it. Everything about it is in data/spectate.json (it travels inside the rules as
/// "spectate.json"), so it stays the same from build to build and effects can be compared. A war on a small planet of a fixed seed. v0.3.11 (v0311-spectate): our men hold a fortress of Age 4 (SpectateFort.cs): a wall with gates and towers, short trenches, bunkers, mines and
/// traps before it, guns, stores and a muster hall behind it, Ox tanks that drive out and come back, and waves of bug nests put down in front of it and sent at it, with Hill bugs, Bomber bugs, Tunnel bugs and a Rocket bug among them. It starts at dusk, so the fight runs into the night. The battle's own script (<see cref="BattleSim"/>, War/BattleSim.War.Spectate.cs) sends the waves, the barrages,
/// the Ox tanks' advance and the tanks' shells; nothing from outside can give an order or cheat (<see cref="BattleSim.Spectated"/>).
/// </summary>
public sealed partial record SpectatePlan // v0.3.10 (v0310-spectate): its aircraft and how it goes on are in SpectateAir.cs
{
    [JsonPropertyName("_")] public string? Note { get; init; }
    /// <summary>The planet's seed: the land, where the ship and the Hive stand.</summary>
    public ulong Seed { get; init; } = 8;
    public WarPart War { get; init; } = new();
    /// <summary>Trench lines, front first: metres behind the wall (below nought: in front of it), metres long, their middle so many metres across, squads of soldiers in it.</summary>
    public TrenchPart[] Trenches { get; init; } = [];
    public GunsPart Guns { get; init; } = new();
    public TanksPart Tanks { get; init; } = new();
    /// <summary>The waves of bugs, by the second of battle they are put down.</summary>
    public WavePart[] Waves { get; init; } = [];
    public BarragePart Barrage { get; init; } = new();
    public AdvancePart Advance { get; init; } = new();
    /// <summary>Seconds between the tanks' shells being filled up again (no trucks come to this battle).</summary>
    public float TankShells { get; init; } = 30;
    /// <summary>Cheat switches the battle runs with (names of <see cref="CheatKind"/>, switches only).</summary>
    public string[] Switches { get; init; } = [];
    /// <summary>v0.1.7 (the owner: "Let spectate bugs start with max research"): lessons of hive.json the Hive knows from the start of this battle, by name (data/spectate.json hiveKnows).</summary>
    public string[] HiveKnows { get; init; } = [];
    /// <summary>v0.3.3 (v033-ages): research of war.json our side knows from the start of this battle, by name (data/spectate.json humansKnow): the age steps, so the scripted economy keeps its timing. No section falls.</summary>
    public string[] HumansKnow { get; init; } = [];
    public LookPart Look { get; init; } = new();
    /// <summary>v0.1.6 (item 10a): how the waves keep pressing the attack once they reach the line, on to the ship.</summary>
    public PressPart Press { get; init; } = new();
    /// <summary>v0.1.6 (item 10b): our side's fixed build order, given as a player gives orders.</summary>
    public EconomyPart Economy { get; init; } = new();
    /// <summary>Numbers of the battle files changed for this battle only, by their settings key ("planet.look.day.start").</summary>
    public Dictionary<string, float> Numbers { get; init; } = [];

    /// <summary>The war: the planet's half size and how far apart the ship and the Hive are (m), and the bugs at home round the Hive. Out: the front line stands so many metres from
    /// the ship towards the Hive, moved on in steps of Step metres (either way) until all its ground is dry and free.</summary>
    public sealed record WarPart { [JsonPropertyName("_")] public string? Note { get; init; } public float Half { get; init; } = 1600; public float Apart { get; init; } = 2400; public int HiveBugs { get; init; } = 500; public float Out { get; init; } = 650; public float Step { get; init; } = 25; }
    public sealed record TrenchPart { [JsonPropertyName("_")] public string? Note { get; init; } public float Back { get; init; } public float Across { get; init; } public float Long { get; init; } = 300; public int Squads { get; init; } public string[] Kits { get; init; } = []; }
    public sealed record GunsPart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public int Howitzers { get; init; } public float HowitzersBack { get; init; } = 170; public int Mortars { get; init; } public float MortarsBack { get; init; } = 85;
        /// <summary>Metres between two pits in a row.</summary>
        public float Gap { get; init; } = 16;
    }
    public sealed record TanksPart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public int Ox { get; init; } public float OxBack { get; init; } = 22; public int HowitzerTanks { get; init; } public float HowitzerTanksBack { get; init; } = 120;
        /// <summary>Metres between two tanks in a row.</summary>
        public float Gap { get; init; } = 45;
        /// <summary>v0.3.11 (v0311-spectate): where each Ox stands behind its gate, and where it goes when it drives out: [across, as its gate; back; across when it is out] (m). None: a row as before, Gap apart.</summary>
        public float[][] OxAt { get; init; } = [];
    }
    /// <summary>At: second of battle. Nests of Size bugs, Fire of them fire nests (Flame bugs), put down Out metres in front of the line across Wide metres, then sent at the line.</summary>
    public sealed record WavePart { [JsonPropertyName("_")] public string? Note { get; init; } public float At { get; init; } public int Nests { get; init; } = 1; public int Size { get; init; } = 125; public int Fire { get; init; } public float Out { get; init; } = 300; public float Wide { get; init; } = 300; }
    /// <summary>Every Every seconds both batteries and the howitzer tanks are told to fire at the thickest bugs between From and To metres in front of the line, counted in squares of
    /// Cell metres; each fires at a strip Wide metres across. With no bugs in reach they look again after Retry seconds.</summary>
    public sealed record BarragePart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public float Every { get; init; } = 20; public float From { get; init; } = 70; public float To { get; init; } = 600; public float Retry { get; init; } = 3; public float Wide { get; init; } = 40; public float Cell { get; init; } = 25;
    }
    /// <summary>v0.3.11 (v0311-spectate): from that second the Ox tanks drive out by the gates, as far ahead of the wall as Outs says (one each time, in turn), hold there Stay seconds, come back in for In seconds to be mended, and go out again. Through a gate they go in file, File seconds apart, by points Gate metres before and behind it, and only with no bug within Clear metres of it; one that stands still further than There metres from its place is told again.</summary>
    public sealed record AdvancePart { [JsonPropertyName("_")] public string? Note { get; init; } public float At { get; init; } = 300; public float[] Outs { get; init; } = [60]; public float Stay { get; init; } = 150; public float In { get; init; } = 45; public float File { get; init; } = 12; public float Gate { get; init; } = 14; public float Clear { get; init; } = 22; public float There { get; init; } = 7; }
    /// <summary>v0.1.6 (item 10a, the owner: "they should continue pressing the attack to destroy the ship"): every Every seconds each nest of the waves that has reached where it was sent
    /// (within Arrive metres), or whose mark is dead or gone, is sent on: at the nearest of our men within Near metres of it, else the nearest building of ours within Near, else the ship.</summary>
    public sealed record PressPart { [JsonPropertyName("_")] public string? Note { get; init; } public float Every { get; init; } = 3; public float Arrive { get; init; } = 30; public float Near { get; init; } = 150; }
    /// <summary>v0.1.6 (item 10b, the owner chose a scripted plan): our side's build order. Steps are given at their second, through the game's own orders (research, make at the ship,
    /// build, switch a works), as a player gives them; one the rules can't take yet is tried again every Every seconds for Patience seconds (a switch: all battle, so a works finished late is switched). Replace keeps the trench posts manned.</summary>
    public sealed record EconomyPart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public StepPart[] Steps { get; init; } = [];
        public float Patience { get; init; } = 240;
        /// <summary>v0.1.6 (review): seconds between looks at the steps; a refused building is moved Nudge metres at a time, Tries tries in all (both ways in turn).</summary>
        public float Every { get; init; } = 1; public int Tries { get; init; } = 13; public float Nudge { get; init; } = 6;
        public ReplacePart Replace { get; init; } = new();
    }
    /// <summary>One step at second At, exactly one of: Research a research's name; Make so Many of a make at the ship (squad, engineers, labourers ...); Build a building's name, Many of
    /// them in a row Gap metres apart, at Ahead metres towards the bugs and Across metres to the side of From ("line": the middle of the front line; "ship"), a line (trench, wire, bank,
    /// traps) Long metres across, a trench line with Squads posts that Replace mans once it is dug, a bunker with one (Squads 1) that Replace sends a squad into once it is finished; Switch: every finished building of that name makes Recipe from then on.</summary>
    public sealed record StepPart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public float At { get; init; }
        public string? Research { get; init; } public string? Make { get; init; } public string? Build { get; init; } public string? Switch { get; init; } public string? Recipe { get; init; }
        public int Many { get; init; } = 1; public string From { get; init; } = "line"; public float Ahead { get; init; } public float Across { get; init; } public float Long { get; init; } public float Gap { get; init; } = 20; public int Squads { get; init; }
    }
    /// <summary>From second From, every Every seconds: a post whose squad is down to fewer than Least able men is empty; a free rifle squad goes to each empty post (front line first),
    /// and the ship is told to make one (the make named Make) for each post still empty, at most Queue waiting at once.</summary>
    public sealed record ReplacePart { [JsonPropertyName("_")] public string? Note { get; init; } public string Make { get; init; } = "squad"; public float From { get; init; } = 30; public float Every { get; init; } = 10; public int Least { get; init; } = 3; public int Queue { get; init; } = 3; }
    /// <summary>Where the camera starts: Back metres behind the front line (less than 0: in front of it), the view Width metres wide, Pitch degrees under the horizon (v0.1.7b: the game's camera, tilted down to the trench and the waves coming).</summary>
    public sealed record LookPart { [JsonPropertyName("_")] public string? Note { get; init; } public float Back { get; init; } = 40; public float Width { get; init; } = 220; public float Pitch { get; init; } = 24; }

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>data/spectate.json as built into the rules.</summary>
    public static SpectatePlan Load()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("spectate.json") ?? throw new InvalidDataException("spectate.json is missing from the rules");
        return Read(s);
    }

    /// <summary>A plan from its words; anything it doesn't know, or a number out of reason, is an error that says what.</summary>
    public static SpectatePlan Read(Stream json)
    {
        try { return Check(JsonSerializer.Deserialize<SpectatePlan>(json, Json) ?? throw new InvalidDataException("spectate.json is empty")); }
        catch (JsonException e) { throw new InvalidDataException("spectate.json: " + e.Message, e); }
    }

    private static SpectatePlan Check(SpectatePlan p)
    {
        void No(string why) => throw new InvalidDataException("spectate.json: " + why);
        if (p.War.Half < 400 || p.War.Apart < 600 || p.War.Apart > p.War.Half * 1.8f) No("the war's half size or distance is out of reason");
        if (p.Look.Pitch is < 12 or > 75 || p.Look.Width is < 12 or > 4000) No("look is out of reason"); if (p.Trenches.Length == 0) No("no trench line"); foreach (var t in p.Trenches) if (t.Long < 10 || t.Back < -200 || t.Squads < 0) No("a trench line is out of reason");
        if (p.Guns.Howitzers < 0 || p.Guns.Mortars < 0 || p.Tanks.Ox < 0 || p.Tanks.HowitzerTanks < 0) No("a count below 0");
        foreach (var w in p.Waves) if (w.At < 0 || w.Nests < 1 || w.Size < 20 || w.Fire < 0 || w.Fire > w.Nests || w.Out < 30 || w.Wide < 0) No($"the wave at {w.At} s is out of reason");
        if (p.Barrage.Every <= 0 || p.Barrage.Retry <= 0 || p.Barrage.Wide < 0 || p.Barrage.Cell < 5 || p.Barrage.To <= p.Barrage.From || p.TankShells <= 0) No("barrage or shells out of reason");
        foreach (var s in p.Switches) if (!Enum.TryParse<CheatKind>(s, out var k) || k >= CheatKind.AllOff) No($"\"{s}\" is not a cheat switch");
        if (p.Press.Every <= 0 || p.Press.Arrive < 1 || p.Press.Near < 0) No("press out of reason");
        var e = p.Economy; if (e.Patience < 0 || e.Every <= 0 || e.Tries < 1 || e.Tries > 100 || e.Nudge < 0 || e.Replace.Every <= 0 || e.Replace.Least < 1 || e.Replace.Queue < 0) No("economy out of reason");
        foreach (var t in e.Steps)
        {
            var acts = (t.Research is null ? 0 : 1) + (t.Make is null ? 0 : 1) + (t.Build is null ? 0 : 1) + (t.Switch is null ? 0 : 1);
            if (acts != 1) No($"the economy step at {t.At} s must do exactly one of research, make, build, switch");
            if (t.At < 0 || t.Many < 1 || t.Many > 40 || t.Squads < 0 || t.Squads > 40 || t.Long < 0 || t.Gap < 0 || t.From is not ("line" or "ship")) No($"the economy step at {t.At} s is out of reason");
            if (t.Switch is not null && t.Recipe is null) No($"the economy step at {t.At} s switches without a recipe");
            if (t.Squads > 0 && t.Build is null) No($"the economy step at {t.At} s has squads but builds nothing");
        }
        if (CheckAir(p) is { Length: > 0 } air) No(air); /* v0.3.10 (v0310-spectate) */ if (CheckFort(p) is { Length: > 0 } fort) No(fort); /* v0.3.11 (v0311-spectate) */ return p;
    }

    /// <summary>The battle's numbers: the game's own with this plan's changes. A key the game doesn't know is an error.</summary>
    public BattleData Data()
    {
        if (Numbers.Count == 0) return BattleData.Load(); var all = BattleNumbers.Own(0, 0);
        foreach (var key in Numbers.Keys) if (all.Find(key) is null) throw new InvalidDataException($"spectate.json changes {key}, which the game doesn't know");
        return all.Make(Numbers);
    }

    /// <summary>The battle, built and staged, at tick 0. Threads: 0 for as many as suit the machine.</summary>
    public BattleSim Make(int threads = 0)
    {
        var sim = BattleSim.NewWar(Seed, new WarSetup(Half: War.Half, Apart: War.Apart, Squads: 0, Bugs: War.HiveBugs, Stock: 1, Works: true) { Colonies = 0 }, Data(), threads); // v0.1.6 (item 10b): with the starter kit, as every war, so there is an economy to run
        try { sim.Stage(this); return sim; } catch { sim.Dispose(); throw; }
    }
}
