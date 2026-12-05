using System.Reflection;
using System.Text.Json;

namespace Dirtside.Sim.Battle;

/// <summary>The numbers of the battle, read from data/battle/*.json (carried inside this library).</summary>
public sealed partial class BattleData
{
    public required Weapon Rifle, Gun, Launcher; public required GrenadeData Grenade; public required Tube Howitzer, Mortar; public required SprayData Spray; public required FireData Fire; public required SmokeData Smoke; public required CommandData Commands; public required BayonetData Bayonet;
    public required KindData[] Kinds; public required string[] BugParts; public required Shell[] Shells;
    public required HouseholdData Household; public required BugTactics Bugs; public required SquadTactics Squads; public required PeopleData People;

    public sealed record Weapon(float Calibre, float Damage, float Pen, float Good, float Most, float Spread, float Shots, int Burst, float Pause, int Magazine, int Magazines, float Reload, float Kg);
    public sealed record GrenadeData(float Calibre, float Kg, float Reach, float Fly, float Fuse, int Each, float Pen, float Damage);
    public sealed record Tube(float Calibre, float Kg, float Fly, float Reload, int Rounds, float Error, float Settled, float Pen, float Damage, float Least, float Clear,
        float Arc, float First, float Blind, float FieldM2, float Thinnest, float SmokeWall, int SnapCrowd, float Danger, float Reach);
    public sealed record FireData(float Lay, float Answer, int Short, int Full, float Within, float Shape, float Click, float SnapFull, float SnapNone, float Resupply);
    public sealed record SmokeData(float Seconds, float Thickens, float Again, float SeeThrough);
    public sealed record CommandData(float TrenchNear, float Space, float Cover, float Away, float Sting);
    public sealed record SprayData(float Reach, float Least, float Fly, float Pause, float Splash, float Damage, float Press, float Spread);
    public sealed record BayonetData(float Damage, float Pause, float Reach);
    public sealed record KindData(string Name, string Side, float Radius, float Height, float Mass, float Health, float Front, float BySide, float Rear, float Top, float Walk, float Run, float Accel, float Turn,
        float Strike, float Pause, float Reach, float Sight, bool Leap, int Shield, int Riders);
    public sealed record Shell(string Name, float Armour, float Health, float Speed, float Signal, float Fire, float Burst);
    public sealed record HouseholdData(int Size, float Shovellers, float Biers, float Beadles, float Censers, float Porters, int Scouts, int Burrows, float SeamShare, string[] Seams);
    public sealed record BugTactics(float ScoutPatience, float ScoutNear, float ReportReach, float Signal, float AccordRise, float AccordForAttack, float AccordLost, int Partners, float MassLeast, float MassMost, float ReadyShare,
        float ReadyPatience, float ProbeShare, float ProbeFrom, float Rush, float NerveLeast, float NerveMost, float Regroup, float SecondFrom, float Spent, int ShelledMove, float ExposedCost, float HeatCost, float FlankOffset, float BreachCall,
        float Mound, float MoundRadius, float MoundPause, int MoundsEach, float GunFade, float CostFade, float CarryQuiet, float Shock, float NoReturn);
    public sealed record SquadTactics(int Size, float FrontShare, int Outposts, float ReserveShare, int Howitzers, int Mortars, int Crew, float Spacing, float OutpostAhead, float OutpostLeave, int OutpostCrowd, float FireFrom, float HoldFire,
        float ReportDelay, float Hear, int GrenadeCrowd, float GrenadeSafe, float Arc, float LowAmmo, int BoxRounds, int DumpLoads, int Breach, float Pressed, float FallShare, float Quiet, float Retake);
    public sealed record PeopleData(float Nerve, float Shaken, float Broken, float Mend, float NerveBack, float LeaderBack, float MateDown, float LeaderDown, float Near, float ShellNear, float PressFade, float Pinned, float Down, float DownBlast,
        float Bleed, float Treat, float TreatMedic, float Back, float BackHealth, float Drag, float RescueReach, float Climb, float Drop, float SkillLeast, float SkillMost);

    /// <summary>What was changed from the game's own to make these, if that is known. For writing it down; the rules don't read it.</summary>
    public IReadOnlyDictionary<string, float>? Changed { get; set; }

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    internal static JsonElement Read(string name, string? folder = null)
    {
        // A folder written before a file existed goes by the game's own.
        if (folder is not null && File.Exists(Path.Combine(folder, name))) return JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(folder, name)));
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("battle." + name) ?? throw new InvalidDataException($"battle data {name} is missing"); return JsonSerializer.Deserialize<JsonElement>(s);
    }

    /// <summary>Reads the numbers; with a folder, from that folder instead of the built-in copy (for trying changes without building).</summary>
    public static BattleData Load(string? folder = null) => Load(n => Read(n, folder));

    /// <summary>The same, from wherever the files come.</summary>
    public static BattleData Load(Func<string, JsonElement> read)
    {
        var w = read("weapons.json"); var b = read("bodies.json"); var t = read("tactics.json"); var r = read("war.json"); var v = read("hive.json"); var p = read("planet.json");
        static T Get<T>(JsonElement e, string n) => e.GetProperty(n).Deserialize<T>(Json) ?? throw new InvalidDataException($"battle data: {n} is empty");
        return new BattleData
        {
            Rifle = Get<Weapon>(w, "rifle"), Gun = Get<Weapon>(w, "gun"), Launcher = Get<Weapon>(w, "launcher"), Grenade = Get<GrenadeData>(w, "grenade"), Howitzer = Get<Tube>(w, "howitzer"), Mortar = Get<Tube>(w, "mortar"),
            Fire = Get<FireData>(w, "fire"), Smoke = Get<SmokeData>(w, "smoke"), Commands = Get<CommandData>(w, "commands"),
            Spray = Get<SprayData>(w, "spray"), Bayonet = Get<BayonetData>(w, "bayonet"), Kinds = Get<KindData[]>(b, "kinds"), BugParts = Get<string[]>(b, "bugParts"), Shells = Get<Shell[]>(b, "shells"),
            Household = Get<HouseholdData>(t, "household"), Bugs = Get<BugTactics>(t, "bugs"), Squads = Get<SquadTactics>(t, "squads"), People = Get<PeopleData>(t, "people"),
            Buildings = Get<BuildingData[]>(r, "buildings"), Recipes = Get<RecipeData[]>(r, "recipes"), Makes = Get<MakeData[]>(r, "makes"), Supply = Get<SupplyData>(r, "supply"), Builders = Get<BuilderData>(r, "builders"), Start = Get<StartData>(r, "start"), Steady = Get<SteadyData>(r, "steady"), March = Get<MarchData>(r.TryGetProperty("march", out _) ? r : Read("war.json"), "march"), Sight = Get<SightData>(r.TryGetProperty("sight", out _) ? r : Read("war.json"), "sight"), Hive = Get<HiveData>(v, "hive"), Armed = Get<ArmedData>(r, "armed"), Planet = Get<PlanetData>(p, "planet"),
        };
    }
}
