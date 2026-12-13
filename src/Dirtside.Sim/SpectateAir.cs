using System.Text.Json.Serialization;

namespace Dirtside.Sim.Battle;

// v0.3.10 (v0310-spectate, issue 93; docs/v0310/20-aircraft-plan.md 6.8): what data/spectate.json says of the aircraft in the Spectate battle ("air") and of how it goes on after its last wave ("goesOn").
// The script that plays them: War/BattleSim.War.SpectateAir.cs, BattleSim.War.SpectateFleet.cs and BattleSim.War.SpectateOn.cs. Its calls stand for the commander's clicks: nothing here flies by itself.
// Names (a load, a call, an aircraft, a research) are looked up when the battle is laid out; one the game doesn't know leaves its step out and stops nothing. Only numbers out of reason are an error (CheckAir).
public sealed partial record SpectatePlan
{
    public AirPart Air { get; init; } = new();
    public GoesOnPart GoesOn { get; init; } = new();

    /// <summary>Knows: the research the aircraft and their loads need, known from the start. Craft: what stands in the hangars' bays, from the home end of the strip on. Squads: rifle squads that stand ready by the strip for the
    /// lifts, kept for them until second Keep; nor does any aircraft circle
    /// for a line longer. Pace: how fast a crowd of bugs comes on (m/s): a line is laid as far ahead of them as they walk until it is flown. Stuck: an aircraft that has stood outside its bay with nothing to do for so many seconds isn't counted
    /// any more: another is made if a bay is empty. Again: seconds between looks at what was lost: a hangar is ordered again, an aircraft made again, as a player orders them; HangarAgain: seconds between looks for a place for that hangar. Guard: our men still under a line this many seconds before it is flown: it is called off.
    /// There: a squad let out so near its goal (m) was brought there; further off it is flown again. SureAfter: a strike that is sure is flown without bugs once it was tried for so many seconds (smoke: at once). Soon: the seconds until a line is flown, where the rules can't tell.
    /// Wall: a wall of smoke lies so many metres nearer to us than the bugs. Hard: how many bugs a great armoured one counts for when rockets look for the thickest.</summary>
    public sealed record AirPart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public string[] Knows { get; init; } = []; public StripPart Strip { get; init; } = new(); public CraftPart[] Craft { get; init; } = []; public int Squads { get; init; } public float Keep { get; init; } = 300;
        public float Again { get; init; } = 10; public float Guard { get; init; } = 4; public float Pace { get; init; } = 2.5f; public float Stuck { get; init; } = 240; public float HangarAgain { get; init; } = 60; public float There { get; init; } = 120; public float SureAfter { get; init; } = 60; public float Soon { get; init; } = 30; public float Wall { get; init; } = 30; public int Hard { get; init; } = 10;
        public ThroughPart Through { get; init; } = new(); public FlockPart Flock { get; init; } = new(); public WaitsPart Waits { get; init; } = new(); public RocketPart Rocket { get; init; } = new(); public WoundedPart Wounded { get; init; } = new(); public AirStep[] Steps { get; init; } = [];
    }
    /// <summary>With no bugs before the line a strike goes for those that broke through: From metres from the ship towards the line, to Back metres behind it; not with less than Least metres of such land.</summary>
    public sealed record ThroughPart { [JsonPropertyName("_")] public string? Note { get; init; } public float From { get; init; } = 60; public float Back { get; init; } = 30; public float Least { get; init; } = 120; }
    /// <summary>Those that fly when the battle begins: in a circle over the ship Round times as wide as the tightest they can turn, and up to three times Step metres over each other.</summary>
    public sealed record FlockPart { [JsonPropertyName("_")] public string? Note { get; init; } public float Round { get; init; } = 1.3f; public float Step { get; init; } = 5; }
    /// <summary>Where the lifts' squads stand: Aside to Most metres beside the strip, looked for in steps of Step metres, and every Along metres along it, Apart metres from each other.</summary>
    public sealed record WaitsPart { [JsonPropertyName("_")] public string? Note { get; init; } public float Aside { get; init; } = 60; public float Most { get; init; } = 180; public float Step { get; init; } = 40; public float Along { get; init; } = 60; public float Apart { get; init; } = 40; }
    /// <summary>The airstrip, Long metres, whole from the start, and Hangars beside it with Hands labourers each. Its home end is looked for round a place Ahead and Across metres from the ship, running Turn degrees from the way to
    /// the bugs (90: to the side of Across), further and further off in steps of Step metres and Turns degrees until it and its hangars fit. Never with an end nearer to the map's edge than Edge metres if it can be helped, or
    /// further ahead of the ship than Front metres. Tries: places looked at closely, at most.</summary>
    public sealed record StripPart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public float Long { get; init; } public int Hangars { get; init; } public int Hands { get; init; } = 3; public float Ahead { get; init; } public float Across { get; init; } public float Turn { get; init; } = 90;
        public float Step { get; init; } = 15; public float Turns { get; init; } = 5; public float Edge { get; init; } public float Front { get; init; } = 300; public int Tries { get; init; } = 2000;
    }
    /// <summary>One aircraft, by its name in craft.json. Load: what hangs under a Sparrow at the start, for one pass (none: what the crew choose). Flies: it is in the air when the battle begins, over the ship.</summary>
    public sealed record CraftPart { [JsonPropertyName("_")] public string? Note { get; init; } public string Kind { get; init; } = ""; public string? Load { get; init; } public bool Flies { get; init; } }
    /// <summary>The Rocket bug: put down Out metres ahead of the line and Across to the side, with a nest of Size. It stays Stays seconds, then goes home; it grows a new missile every Darts seconds until it has brought one
    /// aircraft down (no Basket bug comes). Boxes: the clinker the aircraft it goes for has left to throw. Worn: once a missile has struck that one, it has no more than this share of its health left. Out of reach for WornEvery seconds: another is chosen. Left: the seconds the Billygoat must still have
    /// over its circle when it comes. With no Billygoat there it comes all the same once it was waited for Alone seconds. A place for it is looked for to both sides in steps of Step metres, with none of ours within Clear metres. It is sent after an aircraft only within Within of its
    /// missiles' reach, and no nearer than Beyond times the least they need.</summary>
    public sealed record RocketPart { [JsonPropertyName("_")] public string? Note { get; init; } public float Out { get; init; } = 420; public float Across { get; init; } public int Size { get; init; } = 60; public float Stays { get; init; } = 180; public float Darts { get; init; } = 5; public int Boxes { get; init; } = 2; public float Worn { get; init; } = 0.35f; public float WornEvery { get; init; } = 60; public float Left { get; init; } = 45; public float Alone { get; init; } = 120; public float Step { get; init; } = 40; public float Clear { get; init; } = 60; public float Within { get; init; } = 0.9f; public float Beyond { get; init; } = 2; }
    /// <summary>A squad of Squad men Back metres behind the line and Across to the side, Many of them lying bandaged with Health left, waiting to be carried. Not dry or free there: Step metres further back, and on the other side.</summary>
    public sealed record WoundedPart { [JsonPropertyName("_")] public string? Note { get; init; } public float Back { get; init; } = 110; public float Across { get; init; } = 230; public int Squad { get; init; } = 6; public int Many { get; init; } = 4; public float Step { get; init; } = 20; public float Health { get; init; } = 30; }

    /// <summary>One step of the aircraft's script: from second At on it is tried each second for Patience seconds, then left out; with Every it comes round again so many seconds later. One of:
    /// Call, a row of war.json calls by its kind: "strike" (Loads, one each time, in turn; Sparrows in one line; over the thickest bugs From to To metres ahead of the line and Wide metres across, Clear metres more than its danger from any of
    /// ours; Sure: with no bugs there it is flown all the same, at From; RocketBug: over the known Rocket bug), "cover" (a circle Round metres wide over a place Ahead and Across of the line; nothing while one is flown), "lift" (a free
    /// rifle squad to an empty post of the line, or to Ahead and Across; Way: "land", "ropes", or "turns", one and then the other; only a squad that stands more than Behind metres behind the line; one that is landed comes down Back metres behind its post).
    /// Air: "medics" (a Medic team goes aboard a Lifter Mach 1; told again after After seconds), "answer" (a sergeant's request that has stood After seconds is sent), "rocketBug", "wounded".</summary>
    public sealed record AirStep
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public float At { get; init; } public float Every { get; init; } public float Patience { get; init; } = 60; public string? Call { get; init; } public string? Air { get; init; }
        /// <summary>v0.3.11 (v0311-spectate): a nest put down Ahead and Across of the wall: "hill" (a Hill bug and its nest of Size, sent at the wall), "flight" (Bomber bugs, sent over our guns), "tunnel" (a Tunnel bug of a nest that is there digs to
        /// come up Back metres behind the wall). Never more than Most at once. Call may also be "shelling", "bombing" (over the thickest bugs), "supply", "weapons" or "plug": the ship in orbit.</summary>
        public string? Nest { get; init; } public int Size { get; init; } = 60; public int Most { get; init; } = 1;
        public string[] Loads { get; init; } = []; public int Sparrows { get; init; } = 1; public float From { get; init; } = 60; public float To { get; init; } = 250; public float Wide { get; init; } = 400; public float Clear { get; init; } = 6; public bool Sure { get; init; } public bool RocketBug { get; init; }
        public float Ahead { get; init; } public float Across { get; init; } public float Round { get; init; } = 60; public string Way { get; init; } = "land"; public float Behind { get; init; } = 330; public float Back { get; init; } = 30; public float After { get; init; } = 5;
    }

    /// <summary>The battle after its last wave, for as long as somebody watches. A wave every Every seconds: one nest of Size for each MenPerNest of our riflemen on their feet, Least to Nests of them, Fire of them fire nests, put down Out
    /// metres ahead and Wide across; not while more than BugsMost of the waves' bugs live, but after WaitMost seconds it comes unless more than BugsTop do.
    /// v0.3.11 (v0311-spectate): LivingMost: no wave and no nest of the script's is put down that would bring all the living of both sides over so many: a wave comes with fewer nests.
    /// From second From on, with fewer than MenLeast riflemen left the bugs draw off to Draw metres ahead of the line (in three rows, DrawRow metres apart), until MenBack are there again (Shortest seconds at least, Lull at most; not again within Fights seconds); meanwhile a
    /// squad comes out of the ship every Relief seconds for the empty posts.
    /// Stores: every Stores seconds the ship's stores are filled up, a hangar's when it holds less than HangarLow of its room, the ship's health is kept over ShipLeast, and it makes labourers and Engineers when fewer than Hands and Teams
    /// are left. Tanks: seconds between two lost tanks being replaced; without a gun works one comes out TankOut metres before the ship. Pits: seconds between looks at the gun pits; under Mortars or Howitzers of them, one is built again, in one of PitRows rows;
    /// and our ruins more than ClearBack metres behind the line are marked to be cleared.</summary>
    public sealed record GoesOnPart
    {
        [JsonPropertyName("_")] public string? Note { get; init; }
        public float Every { get; init; } = 80; public int Nests { get; init; } = 8; public int Least { get; init; } = 2; public float MenPerNest { get; init; } = 45; public int Size { get; init; } = 125; public int Fire { get; init; } = 2; public float Out { get; init; } = 380; public float Wide { get; init; } = 480;
        public int BugsMost { get; init; } = 1400; public float WaitMost { get; init; } = 200; public int BugsTop { get; init; } = 2800; public int LivingMost { get; init; } = 3400; public float From { get; init; } = 150; public int MenLeast { get; init; } = 130; public int MenBack { get; init; } = 280; public float Draw { get; init; } = 650; public float DrawRow { get; init; } = 60; public float Shortest { get; init; } = 40; public float Lull { get; init; } = 240; public float Fights { get; init; } = 90; public float Relief { get; init; } = 12;
        public float Stores { get; init; } = 20; public float HangarLow { get; init; } = 0.35f; public float ShipLeast { get; init; } = 0.9f; public int Hands { get; init; } = 40; public int Teams { get; init; } = 3; public float Tanks { get; init; } = 75; public float Pits { get; init; } = 60; public int Mortars { get; init; } = 8; public int Howitzers { get; init; } = 6; public float ClearBack { get; init; } = 60; public float TankOut { get; init; } = 55; public int PitRows { get; init; } = 3;
    }

    /// <summary>Check's part for both: what is wrong, "" when nothing is.</summary>
    private static string CheckAir(SpectatePlan p)
    {
        var a = p.Air; var s = a.Strip; var r = a.Rocket; var w = a.Wounded; var g = p.GoesOn;
        if (s.Long is < 0 or > 900 || s.Hangars is < 0 or > 16 || s.Hands is < 0 or > 12 || s.Step < 1 || s.Turns < 1 || s.Edge < 0 || s.Tries is < 0 or > 20000) return "air's strip is out of reason"; if (a.Again < 1 || a.Guard < 0 || a.Pace is < 0 or > 10 || a.Stuck < 60 || a.Squads is < 0 or > 8 || a.HangarAgain < 1 || a.There < 0 || a.SureAfter < 0 || a.Soon < 0 || a.Wall < 0 || a.Hard is < 1 or > 1000) return "air is out of reason";
        var b = a.Through; var f = a.Flock; var q = a.Waits; if (b.From < 0 || b.Back < 0 || b.Least < 0 || f.Round < 1 || f.Step < 0 || q.Aside < 0 || q.Step < 1 || q.Along < 1 || q.Apart < 0) return "air's through, flock or waits are out of reason";
        if (r.Out < 100 || r.Size is < 20 or > 125 || r.Stays < 10 || r.Darts < 1 || r.Boxes < 0 || r.Worn is <= 0 or > 1 || r.WornEvery < 5 || r.Alone < 0 || r.Step < 0 || r.Clear < 0 || r.Within is <= 0 or > 1 || r.Beyond < 0 || w.Step < 0 || w.Health < 1 || w.Squad is < 1 or > 12 || w.Many < 0) return "air's Rocket bug or its wounded are out of reason";
        foreach (var t in a.Steps)
        {
            if ((t.Call is null ? 0 : 1) + (t.Air is null ? 0 : 1) + (t.Nest is null ? 0 : 1) != 1) return $"the air step at {t.At} s must do exactly one of call, air, nest"; if (t.Size is < 1 or > 125 || t.Most < 1) return $"the air step at {t.At} s: its nest is out of reason"; if (t.At < 0 || t.Every < 0 || t.Patience < 0 || t.Sparrows is < 1 or > 4 || t.To < t.From || t.Wide < 25 || t.Round < 1 || t.After < 0 || !float.IsFinite(t.Ahead + t.Across + t.Clear)) return $"the air step at {t.At} s is out of reason";
        }
        return g.LivingMost < 500 || g.Every < 5 || g.Nests < 1 || g.Least < 0 || g.MenPerNest < 1 || g.Size < 20 || g.Fire < 0 || g.Out < 30 || g.Wide < 0 || g.BugsMost < 0 || g.BugsTop < g.BugsMost || g.DrawRow < 0 || g.TankOut < 0 || g.PitRows is < 1 or > 10 || g.WaitMost < 0 || g.Draw < 100 || g.Lull < g.Shortest || g.Relief < 1 || g.Stores < 1 || g.HangarLow is < 0 or > 1 || g.ShipLeast is < 0 or > 1 || g.Tanks < 1 || g.Pits < 1 || g.ClearBack < 0 || g.Hands < 0 || g.Teams < 0 ? "goesOn is out of reason" : "";
    }
}
