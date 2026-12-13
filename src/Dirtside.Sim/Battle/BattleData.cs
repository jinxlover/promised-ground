using System.Reflection;
using System.Text.Json;

namespace Dirtside.Sim.Battle;

/// <summary>The numbers of the battle, read from data/battle/*.json (carried inside this library).</summary>
public sealed partial class BattleData
{
    public required Weapon Rifle, Gun, Launcher; public required GrenadeData Grenade; public required Tube Howitzer, Mortar; public required SprayData Spray; public required FireData Fire; public required SmokeData Smoke; public required CommandData Commands; public required BayonetData Bayonet;
    public required KindData[] Kinds; public required string[] BugParts; public required Shell[] Shells;
    public required HouseholdData Household; public required BugTactics Bugs; public required SquadTactics Squads; public required PeopleData People;
    // ---- Build 3 (EXEC.md section 3 H). Read from the file if it has them, else from the game's own, so folders written before still load.
    public required Weapon Flamer, Shortgun, Marksman; public required GasData Gas; public required FlameData Flame; public required FireHouseholdData FireHousehold;

    /// <param name="Rocket">The launcher only (Build 4): the rocket in flight and the back-blast.</param>
    public sealed record Weapon(float Calibre, float Damage, float Pen, float Good, float Most, float Spread, float Shots, int Burst, float Pause, int Magazine, int Magazines, float Reload, float Kg, RocketData? Rocket = null, float VsBuildings = 1, BoltData? Bolt = null, float AimIn = 0, int Fan = 0, float FanDeg = 0, float Knock = 0); // v0.1.2 (C0): Bolt (lasers W2), AimIn (rooms W4: seconds to bring the weapon up), Fan, FanDeg, Knock (the short gun, rooms W4). v0.1.1 (A1.5): VsBuildings: times its damage against buildings
    public sealed record GrenadeData(float Calibre, float Kg, float Reach, float Fly, float Fuse, int Each, float Pen, float Damage, float VsBuildings = 1);
    public sealed record Tube(float Calibre, float Kg, float Fly, float Reload, int Rounds, float Error, float Settled, float Pen, float Damage, float Least, float Clear,
        float Arc, float First, float Blind, float FieldM2, float Thinnest, float SmokeWall, int SnapCrowd, float Danger, float Reach, float VsBuildings = 1, float PerKm = 0, /* v0.3.2 (contract; v032-guns, G04): a walking barrage's front per gun and its depth (m) */ float WalkFront = 10, float WalkDeep = 12); // v0.1.2 (C0; artillery W2): PerKm: drift (m) for each km of range
    public sealed record FireData(float Lay, float Answer, int Short, int Full, float Within, float Shape, float Click, float SnapFull, float SnapNone, float Resupply, float Sure = 2.5f, float ShareNear = 35, float ShareWeight = 1); // v0.1.2 (C0; artillery W2): Sure: the mark's edge at so many sigma of drift holds every shell. v0.1.6 (item 4): ShareNear, ShareWeight: guns choosing their own targets share them out
    public sealed record SmokeData(float Seconds, float Thickens, float Again, float SeeThrough);
    /// <param name="TrenchSpace">Metres between men along a trench. TrenchShare: share of a squad that must fit in a trench before they take it.</param>
    /// <param name="HighCover">Cover from which a place counts as high cover; LowCover: as low cover (<see cref="CoverLevel"/>).</param>
    /// <param name="IdleWait">Seconds a squad stands idle before it looks for cover. IdleCoverReach: how far it goes for it. IdleLook: seconds between looks. IdleGain: cover it must gain to move.
    /// IdleBuildingNear: men this near a building idle at it.</param>
    public sealed record CommandData(float TrenchNear, float Space, float Cover, float Away, float Sting, float TrenchSpace = 1.25f, float TrenchShare = 0.6f, float HighCover = 0.68f, float LowCover = 0.35f,
        float IdleWait = 6, float IdleCoverReach = 25, float IdleLook = 20, float IdleGain = 0.5f, float IdleBuildingNear = 15,
        float FormSnap = 10, float RingLeast = 4, float RingMost = 150, float ForceWindow = 0.35f, float FormLeash = 0.5f, /* v0.3.1 (contract) */ float OverflowReach = 60, float RoofBonus = 0.3f, /* v0.3.9 (contract; v039-orders): a double right-click: the second within this many pixels of the first */ float ForcePixels = 12); // v0.1.4 (orders, note 1): FormLeash: a man in a formation moves at most this share of the gap to the next man from his own place, for cover // Build 5 (AB 27-29; men W2): each man into cover this near his place; the ring dragged from least to most m; seconds a split is remembered for a forced order
    /// <summary>The Glue bug's throw: today glue; the grenade (smoke, gas, a blast) once the bug-arms track is in. CloseAt: our melee this near the target before gas is thrown. SmokeWide, GasWide: metres; HeKg: the blast.</summary>
    public sealed record SprayData(float Reach, float Least, float Fly, float Pause, float Splash, float Damage, float Press, float Spread, float CloseAt = 40, float SmokeWide = 14, float SmokeSeconds = 40, float GasWide = 9, float GasSeconds = 30, float HeKg = 0.4f);
    /// <summary>Gas on men. Nerve: lost each second inside. DropAfter: seconds inside before he falls asleep (until a medic or the bugs carry him). Fade: gas taken in that leaves him each second outside.</summary>
    public sealed record GasData(float Nerve = 6, float DropAfter = 12, float Fade = 0.5f);
    /// <summary>The Flame bug's gout. Reach, Least: metres; Pause: seconds between; Spread: miss by (m); Wide: what it lands on (m); Damage, Press, Nerve: to men there; DugIn: times that to men dug in;
    /// Burn: seconds the fire stays; Hot: damage a second to men in it.</summary>
    public sealed record FlameData(float Reach = 25, float Least = 4, float Pause = 3, float Spread = 1.5f, float Wide = 2.5f, float Damage = 45, float Press = 0.8f, float Nerve = 6, float DugIn = 1.2f, float Burn = 6, float Hot = 8);
    /// <summary>A fire nest's mix (the Hive's lesson "flame"): shares of each kind; the rest are Blade bugs.</summary>
    public sealed record FireHouseholdData(float Tapers = 0.3f, float Censers = 0.08f, float Shovellers = 0.1f, float Beadles = 0.03f, float Porters = 0.05f, float Biers = 0, /* v0.3.1 (contract) */ float Chrisms = 0, /* v0.3.3 (contract; v033-pit) */ float Lychs = 0);
    public sealed record BayonetData(float Damage, float Pause, float Reach, float VsBuildings = 1);
    public sealed record KindData(string Name, string Side, float Radius, float Height, float Mass, float Health, float Front, float BySide, float Rear, float Top, float Walk, float Run, float Accel, float Turn,
        float Strike, float Pause, float Reach, float Sight, bool Leap, int Shield, float Litres = 0, string Juice = "none", /* v0.3.1 (contract) */ float Skitter = 0, /* v0.3.3 (contract; v033-bomber): a flyer's cruise height (m), 0 a walker */ float Flies = 0)
    {
        /// <summary>What it bleeds as a liquid kind (Earth/Liquid.cs): 0 blood, 1 bug juice, -1 nothing (vehicles).</summary>
        public int Fluid() => Juice switch { "blood" => 0, "bug" => 1, _ => -1 };
    } // Build 5 (U 6): litres of blood or bug juice in the body, and which ("blood", "bug", "none")
    /// <param name="Flame">A Flame bug of this shell: times its reach and damage.</param>
    public sealed record Shell(string Name, float Armour, float Health, float Speed, float Signal, float Fire, float Burst, float Flame = 1);
    public sealed record HouseholdData(int Size, float Shovellers, float Biers, float Beadles, float Censers, float Porters, int Scouts, int Burrows, float SeamShare, string[] Seams, float Biters = 0, /* v0.3.1 (contract) */ float Chrisms = 0, /* v0.3.3 (contract; v033-pit): Lychs, once the Hive knows "pits" */ float Lychs = 0); // v0.1.2 (defences W3): Biters, the wire-cutters (tactics.json household.biters)
    public sealed record BugTactics(float ScoutPatience, float ScoutNear, float ReportReach, float Signal, float AccordRise, float AccordForAttack, float AccordLost, int Partners, float MassLeast, float MassMost, float ReadyShare,
        float ReadyPatience, float ProbeShare, float ProbeFrom, float Rush, float NerveLeast, float NerveMost, float Regroup, float SecondFrom, float Spent, int ShelledMove, float ExposedCost, float HeatCost, float FlankOffset, float BreachCall,
        float Mound, float MoundRadius, float MoundPause, int MoundsEach, float GunFade, float CostFade, float CarryQuiet, float Shock, float NoReturn, /* v0.3.1 (contract) */ StrideData? Stride = null, FrontData? Front = null, float SprayPace = 3.6f, MarchLeastData? March = null, CrowdCoverData? Crowd = null, HurtBackData? Hurt = null, CoverWeightData? Cover = null, PickData? Pick = null, WillData? Will = null, /* v0.3.6 (v036-bughand, D23): a held nest within this many metres of its point counts as idle */ float IdleNear = 30);
    public sealed record SquadTactics(int Size, float FrontShare, int Outposts, float ReserveShare, int Howitzers, int Mortars, int Crew, float Spacing, float OutpostAhead, float OutpostLeave, int OutpostCrowd, float FireFrom, float HoldFire,
        float ReportDelay, float Hear, int GrenadeCrowd, float GrenadeSafe, float Arc, float LowAmmo, int BoxRounds, int DumpLoads, int Breach, float Pressed, float FallShare, float Quiet, float Retake, int Most = 60,
        float PostGap = 1.8f, float LineGap = 6, float CloseEnough = 3, float CloseCrowd = 3, float StallAfter = 2.5f, int StallTries = 4, float StallTurn = 1, float StallRest = 12, int LookAhead = 10, int TrenchCost = 6, float StallClear = 10, /* v0.3.1 (contract) */ int[]? TeamA = null, int[]? TeamB = null, float RushMost = 20, float BoundCover = 6, float BoundEvery = 4, int MergeBelow = 2, float MergeReach = 40, float TravelGap = 3, float PickChrism = -20, float PickChrismMarksman = -250, /* v0.3.1 (infantry review) */ float FileAt = 15, /* v0.3.3 (contract; v033-bomber): m added to a man's choice of a Mourner, a gunner's, a marksman's */ float PickMourner = 0, float PickMournerGun = -25, float PickMournerMarksman = 10); // v0.1.2 (squads W4): Most: the most men in one squad (a band counts as one); the rest: BattleSim.Move.cs, BattleSim.Bands.cs
    /// <summary>v0.3.9 (v039-temper): how much a man's temper does at its ends. Nerve: courage added to the steadiest, taken from the shakiest; Fear: share less, or more, that fear takes; Pause: share
    /// longer a patient man's pause between bursts, or shorter a hasty one's; Aim: share truer, or wider, they shoot.</summary>
    public sealed record TemperData(float Nerve = 8, float Fear = 0.15f, float Pause = 0.12f, float Aim = 0.1f);
    /// <summary>Ranks earned by fights lived through. Least: seconds in contact that make a fight; Calm: seconds without, after which it is over. One step: Fights: that many in all; Nerve: courage
    /// added; Aim: times how wide he shoots.</summary>
    public sealed record RanksData(float Least = 8, float Calm = 20, RankData[]? Steps = null);
    public sealed record RankData(string Name, int Fights, float Nerve, float Aim);
    /// <summary>Wrecks as cover. Wide, Long: a vehicle wreck's block, half across and half along, as a share of the vehicle's radius; High: its height (m; 0: no cover; over 1 they can't shoot over it); Off: how far from its side
    /// men stand; Squad: how far from its middle (m) a squad knows of wrecks, rubble and carcasses.</summary>
    public sealed record ShelterData(float Wide = 0.6f, float Long = 1.3f, float High = 0.9f, float Off = 1.2f, float Squad = 45);
    /// <summary>Half a squad round the side. Every: seconds between thoughts of it; Men: able men it needs; Least: men who must be free to go; Per: at most so many bugs in sight a man; Near, Far: the
    /// bugs at least and at most so far (m); Nerve: share of ordinary courage the squad needs; Out, Ahead: how far to the side and forward (m); Leash: never further than that; Gap: m between them;
    /// Stay: seconds at most (0: never); Back: they come back when a bug is this near the squad (m).</summary>
    public sealed record FlankingData(float Every = 6, int Men = 6, int Least = 2, float Per = 1.5f, float Near = 25, float Far = 80, float Nerve = 0.6f, float Out = 24, float Ahead = 10, float Leash = 30, float Gap = 3, float Stay = 25, float Back = 15);
    /// <summary>v0.3.9 (v039-signs), tactics.json "signs". Most: the share of a squad's men pinned or broken from which the word over it says so; UnderFire: the share of "pinned" their mean press
    /// must pass for "Under fire". Duck: a pause between bursts at least this long is spent ducked; Rise: seconds before his next burst at which he comes up. BlindFrom: the share of "pinned" from
    /// which he fires over the top blind; BlindAim: how much wider that goes. Lean: m he leans out at a corner. Signal: seconds of the sergeant's signal. Glance, GlanceFor: every so many
    /// seconds a man looks at his sergeant for so many.</summary>
    public sealed record SignsData(float Most = 0.5f, float UnderFire = 0.25f, float Duck = 0.5f, float Rise = 0.35f, float BlindFrom = 0.6f, float BlindAim = 3, float Lean = 0.7f, float Signal = 1.6f, float Glance = 20, float GlanceFor = 2);

    public sealed record PeopleData(float Nerve, float Shaken, float Broken, float Mend, float NerveBack, float LeaderBack, float MateDown, float LeaderDown, float Near, float ShellNear, float PressFade, float Pinned, float Down, float DownBlast,
        float Bleed, float Treat, float TreatMedic, float Back, float BackHealth, float Drag, float RescueReach, float Climb, float Drop, float SkillLeast, float SkillMost, /* v0.3.1 (contract) */ float DragTo = 15, float RescueRetry = 20, float CrowdFear = 0.4f, float FriendsBack = 0.3f, float LedFade = 0.4f, /* v0.3.9 (v039-motions): seconds a hit man flinches; the moves down into a trench and over a bank */ float Flinch = 0.45f, float DropIn = 0.7f, float Vault = 1.2f);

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
        var w = read("weapons.json"); var b = read("bodies.json"); var t = read("tactics.json"); var r = read("war.json"); var v = read("hive.json"); var p = read("planet.json"); var st = read("steer.json"); var wk = read("works.json"); var cr = read("craft.json"); var sr = read("strip.json"); /* v0.3.10 (contract) */
        static T Get<T>(JsonElement e, string n) => e.GetProperty(n).Deserialize<T>(Json) ?? throw new InvalidDataException($"battle data: {n} is empty");
        static T Or<T>(JsonElement e, string file, string n) => Get<T>(e.TryGetProperty(n, out _) ? e : Read(file), n); // a part added later: the game's own when a folder lacks it
        return new BattleData
        {
            Rifle = Get<Weapon>(w, "rifle"), Gun = Get<Weapon>(w, "gun"), Launcher = Get<Weapon>(w, "launcher"), Grenade = Get<GrenadeData>(w, "grenade"), Howitzer = Get<Tube>(w, "howitzer"), Mortar = Get<Tube>(w, "mortar"),
            Fire = Get<FireData>(w, "fire"), Smoke = Get<SmokeData>(w, "smoke"), Commands = Get<CommandData>(w, "commands"),
            Spray = Get<SprayData>(w, "spray"), Bayonet = Get<BayonetData>(w, "bayonet"), Kinds = Get<KindData[]>(b, "kinds"), BugParts = Get<string[]>(b, "bugParts"), Shells = Get<Shell[]>(b, "shells"),
            Household = Get<HouseholdData>(t, "household"), Bugs = Get<BugTactics>(t, "bugs"), Squads = Get<SquadTactics>(t, "squads"), People = Get<PeopleData>(t, "people"),
            Buildings = Get<BuildingData[]>(r, "buildings"), Recipes = Get<RecipeData[]>(r, "recipes"), Makes = Get<MakeData[]>(r, "makes"), Supply = Get<SupplyData>(r, "supply"), Builders = Get<BuilderData>(r, "builders"), Start = Get<StartData>(r, "start"), Steady = Get<SteadyData>(r, "steady"), March = Get<MarchData>(r.TryGetProperty("march", out _) ? r : Read("war.json"), "march"), Sight = Get<SightData>(r.TryGetProperty("sight", out _) ? r : Read("war.json"), "sight"), Hive = Get<HiveData>(v, "hive"), Planet = Get<PlanetData>(p, "planet"),
            Flamer = Or<Weapon>(w, "weapons.json", "flamer"), Shortgun = Or<Weapon>(w, "weapons.json", "shortgun"), Marksman = Or<Weapon>(w, "weapons.json", "marksman"), Gas = Or<GasData>(w, "weapons.json", "gas"), Flame = Or<FlameData>(w, "weapons.json", "flame"),
            FireHousehold = Or<FireHouseholdData>(t, "tactics.json", "fireHousehold"),
            BugPlayer = Or<BugPlayerData>(v, "hive.json", "bugPlayer"),
            Bunker = Or<BunkerData>(r, "war.json", "bunker"), Board = Or<BoardData>(r, "war.json", "board"), Rally = Or<RallyData>(r, "war.json", "rally"), Plough = Or<PloughData>(r, "war.json", "plough"), Medics = Or<MedicsData>(r, "war.json", "medics"),
            Kits = Or<KitData[]>(r, "war.json", "kits"), Kit = Or<KitSlots>(r, "war.json", "kit"), Veterancy = Or<VeterancyData>(r, "war.json", "veterancy"), Drawing = Or<DrawingData>(r, "war.json", "drawing"), Commander = Or<CommanderData>(r, "war.json", "commander"),
            // ---- Build 4 (War/Build4Data.cs)
            Steer = Get<SteerData>(st, "steer"), Works = Get<WorksData>(wk, "works"), GunTank = Or<GunTankData>(r, "war.json", "gunTank"), BattleTank = Or<BattleTankData>(r, "war.json", "battleTank"),
            Ground = Or<GroundData>(r, "war.json", "ground"), Thrown = Or<ThrownData>(b, "bodies.json", "thrown"),
            // ---- Build 5 (War/Build5Data.cs)
            Liquid = Or<LiquidData>(r, "war.json", "liquid"), Influence = Or<InfluenceData>(r, "war.json", "influence"), RocketTruck = Or<RocketTruckData>(r, "war.json", "rocketTruck"),
            RepairDepot = Or<RepairDepotData>(r, "war.json", "repairDepot"), Wrecks = Or<WrecksData>(r, "war.json", "wrecks"), Ruins = Or<RuinsData>(r, "war.json", "ruins"), Crews = Or<CrewsData>(r, "war.json", "crews"),
            Detach = Or<DetachData>(r, "war.json", "detach"), DigIn = Or<DigInData>(r, "war.json", "digIn"), Deconstruct = Or<DeconstructData>(r, "war.json", "deconstruct"), VehicleLooks = Or<VehicleLooksData>(r, "war.json", "vehicleLooks"), StarterKit = Or<StarterKitData>(r, "war.json", "starterKit"), Benches = Or<BenchesData>(b, "bodies.json", "benches"),
            Poses = Or<PosesData>(t, "tactics.json", "poses"), Signs = Or<SignsData>(t, "tactics.json", "signs"), Temper = Or<TemperData>(t, "tactics.json", "temper"), Ranks = Or<RanksData>(t, "tactics.json", "ranks"), Shelter = Or<ShelterData>(t, "tactics.json", "shelter"), Flanking = Or<FlankingData>(t, "tactics.json", "flanking"), SelfCare = Or<SelfCareData>(t, "tactics.json", "selfCare"), Salvo = Or<SalvoData>(w, "weapons.json", "salvo"), Look = Or<PlanetLook>(p, "planet.json", "look"),
            // ---- v0.1.2 (War/V012Data.cs)
            Population = Or<PopulationData>(r, "war.json", "population"), Carry = Or<LabourCarryData>(r, "war.json", "carry"), Guns = Or<GunsData>(r, "war.json", "guns"), Night = Or<NightData>(r, "war.json", "night"),
            Light = Or<LightData>(r, "war.json", "light"), Wire = Or<WireData>(r, "war.json", "wire"), Traps = Or<TrapsData>(r, "war.json", "traps"), Defences = Or<DefencesData>(r, "war.json", "defences"),
            Clear = Or<ClearData>(r, "war.json", "clear"), Transport = Or<TransportData>(r, "war.json", "transport"),
            BoltsMost = Or<int>(w, "weapons.json", "boltsMost"), BoltPierceAt = Or<float>(w, "weapons.json", "boltPierceAt"), BoltFriendClear = Or<float>(w, "weapons.json", "boltFriendClear"),
            Kills = Get<KillsData>(read("kills.json"), "kills"), Drive = Get<DriveData>(read("drive.json"), "drive"), Stacks = Get<StacksData>(read("stacks.json"), "stacks"), Items = Get<ItemsData>(read("items.json"), "items"),
            Armour = Get<ArmourData>(read("armour.json"), "armour"),
            Storage = Or<StorageData>(r, "war.json", "storage"), // v0.1.4 (note 9, War/StoreData.cs)
            Sergeant = Or<SergeantData>(t, "tactics.json", "sergeant"), // v0.1.2 (sergeant W5, War/BattleSim.War.Sergeant.cs)
            GunCrew = Or<GunCrewData>(r, "war.json", "gunCrew"), // v0.1.6 (crews, War/V016CrewData.cs)
            HumanAi = Or<HumanAiData>(r, "war.json", "humanAi"),
            // ---- v0.3.1 (contract, War/V031Data.cs)
            Burst = Or<BurstData>(w, "weapons.json", "burst"), Chrism = Or<ChrismData>(t, "tactics.json", "chrism"), Press = Or<PressData>(t, "tactics.json", "press"), Escort = Or<EscortData>(t, "tactics.json", "escort"),
            Danger = Or<DangerData>(v, "hive.json", "danger"), Flank = Or<FlankData>(v, "hive.json", "flank"), Memory = Or<MemoryData>(v, "hive.json", "memory"), Ragdoll = Or<RagdollData>(p, "planet.json", "ragdoll"), Backs = Or<BackPoint[]>(b, "bodies.json", "backs"),
            // ---- v0.3.2 (contract, War/V032Data.cs)
            Overhead = Or<OverheadData>(r, "war.json", "overhead"), Calls = Or<CallData[]>(r, "war.json", "calls"), Mines = Or<MinesData>(r, "war.json", "mines"), Flares = Or<FlaresData>(r, "war.json", "flares"),
            Hold = Or<HoldData>(w, "weapons.json", "hold"), Walk = Or<WalkData>(w, "weapons.json", "walk"), OxShells = Or<OxShellsData>(read("armour.json"), "armour.json", "oxShells"),
            // ---- v0.3.3 (contract, War/V033Data.cs)
            Verger = Or<VergerData>(t, "tactics.json", "verger"), Mourner = Or<MournerData>(t, "tactics.json", "mourner"), Ages = Or<AgesData>(r, "war.json", "ages"), Growths = Or<GrowthsData>(v, "hive.json", "growths"),
            // ---- v0.3.4 (contract, War/V034Data.cs)
            Walls = Or<WallsData>(r, "war.json", "walls"), Gate = Or<GateData>(r, "war.json", "gate"), Ridge = Or<RidgeData>(r, "war.json", "ridge"), SkyGun = Or<SkyGunData>(r, "war.json", "skyGun"),
            SkyRound = Or<SkyRoundData>(r, "war.json", "skyRound"), GunNest = Or<GunNestData>(r, "war.json", "gunNest"), Thatch = Or<ThatchData>(r, "war.json", "thatch"), Muster = Or<MusterData>(r, "war.json", "muster"),
            Magazine = Or<MagazineData>(r, "war.json", "magazine"), Quarry = Or<QuarryData>(r, "war.json", "quarry"), BuildPages = Or<string[]>(r, "war.json", "buildPages"),
            Warrens = Or<WarrensData>(v, "hive.json", "warrens"), Husk = Or<HuskData>(v, "hive.json", "husk"), Strip = Or<StripData>(v, "hive.json", "strip"), Cistern = Or<CisternData>(v, "hive.json", "cistern"),
            Feeling = Or<FeelingData>(v, "hive.json", "feeling"), Loads = Or<LoadsData>(v, "hive.json", "loads"), Ridges = Or<HiveRidgesData>(v, "hive.json", "ridges"),
            // ---- v0.3.5 (contract, War/V035Data.cs)
            Burning = Or<BurningData>(r, "war.json", "burning"), FireHere = Or<FireHereData>(r, "war.json", "fireHere"), Recrew = Or<RecrewData>(r, "war.json", "recrew"),
            Carcass = Or<CarcassData>(r, "war.json", "carcass"), Raid = Or<RaidData>(r, "war.json", "raid"),
            // ---- v0.3.9 (contract; War/BattleSim.War.Chain.cs, Intent.cs, Man.cs)
            Chain = Or<ChainData>(t, "tactics.json", "chain"), Intent = Or<IntentData>(t, "tactics.json", "intent"), Manning = Or<ManningData>(t, "tactics.json", "manning"),
            // ---- v0.3.10 (contract, War/V0310Data.cs)
            Aircraft = Get<AircraftData[]>(cr, "aircraft"), CraftLoads = Get<CraftLoadData[]>(cr, "craftLoads"), Craft = Get<CraftData>(cr, "craft"), Strike = Get<StrikeData>(cr, "strike"), Cover = Get<CoverData>(cr, "cover"), Lifting = Get<LiftingData>(cr, "lifting"), MedicLift = Get<MedicLiftData>(cr, "medicLift"), Asks = Get<AsksData>(cr, "asks"), Clinker = Get<ClinkerData>(cr, "clinker"),
            Airstrip = Get<AirstripData>(sr, "airstrip"), Hangar = Get<HangarData>(sr, "hangar"), Snuffer = Or<SnufferData>(t, "tactics.json", "snuffer"), Woods = Or<WoodsData>(t, "tactics.json", "woods"), HiveAir = Or<HiveAirData>(v, "hive.json", "hiveAir") /* v0310-minds */,
        };
    }
}
